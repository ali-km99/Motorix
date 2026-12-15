using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Modules.Finance.Costs;

/// <summary>
/// تعديل التوزيع بعد الترحيل (07 §6.3 — SC-15/28):
/// مستند AllocationAdjustment بدلتا ± صفراً بالعملتين — إعادة تصنيف بين السيارات فقط،
/// **صفر حركات خزينة** (أي محاولة حركة = 409)، والمستند الأصلي والتزامه لا يتأثران.
/// </summary>
public sealed class CostAdjustmentService : ICostAdjustmentService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IPeriodService _periods;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;

    public CostAdjustmentService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IPeriodService periods,
        IJournalBuilder journals,
        IDocumentNumbering numbering)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _periods = periods;
        _journals = journals;
        _numbering = numbering;
    }

    public async Task<CostDocumentDto> CreateAsync(CreateAllocationAdjustmentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var costDocument = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == request.CostDocumentId && d.TenantId == tenantId)
            ?? throw new NotFoundException("cost document not found");
        if (costDocument.DocType != (int)DocType.CostDocument || costDocument.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "adjustments require a posted cost document");
        }

        var details = _db.Set<CostDocumentDetails>().FirstOrDefault(d => d.CostDocumentId == costDocument.Id);
        if (details is null || details.Treatment != 1)
        {
            throw new AppValidationException("allocation adjustments apply to capitalized cost documents only");
        }

        var deltas = request.Deltas?.ToList() ?? new List<AllocationAdjustmentSpec>();
        if (deltas.Count == 0)
        {
            throw new AppValidationException("adjustment requires deltas");
        }

        if (deltas.Select(d => d.CarId).Distinct().Count() != deltas.Count)
        {
            throw new AppValidationException("duplicate car in adjustment deltas");
        }

        var allocatedCars = _db.Set<CostAllocations>()
            .Where(a => a.CostDocumentId == costDocument.Id && a.AllocationDocumentId == costDocument.Id)
            .Select(a => a.CarId)
            .ToHashSet();
        foreach (var delta in deltas)
        {
            if (!allocatedCars.Contains(delta.CarId))
            {
                throw new AppValidationException("adjustment car must already be allocated on the cost document");
            }

            if (!FinancialPrecision.HasScale(delta.DeltaOriginal, FinancialPrecision.AmountScale)
                || !FinancialPrecision.HasScale(delta.DeltaFunctional, FinancialPrecision.AmountScale))
            {
                throw new AppValidationException("delta amounts exceed 4 decimal places");
            }
        }

        // الدلتا صفراء بالعملتين — وإلا 400 (07 §6.3)
        if (FinancialPrecision.RoundAmount(deltas.Sum(d => d.DeltaOriginal)) != 0
            || FinancialPrecision.RoundAmount(deltas.Sum(d => d.DeltaFunctional)) != 0)
        {
            throw new AppValidationException("adjustment deltas must sum to zero in both currencies");
        }

        var now = _clock.UtcNow;
        FinancialDocuments adjustment = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                var period = await _periods.ResolveOrCreateOpenAsync(tenantId, now, ct);
                var number = await _numbering.GetNextAsync(tenantId, DocType.AllocationAdjustment, ct);
                adjustment = new FinancialDocuments
                {
                    TenantId = tenantId,
                    DocType = (int)DocType.AllocationAdjustment,
                    DocNumber = DocNumbers.Format(DocType.AllocationAdjustment, number),
                    DocDate = now,
                    Status = (int)DocumentStatus.Posted,
                    CurrencyCode = costDocument.CurrencyCode,
                    OriginalAmount = FinancialPrecision.RoundAmount(deltas.Where(d => d.DeltaOriginal > 0).Sum(d => d.DeltaOriginal)),
                    RecognitionRate = costDocument.RecognitionRate,
                    FunctionalAmount = FinancialPrecision.RoundAmount(deltas.Where(d => d.DeltaFunctional > 0).Sum(d => d.DeltaFunctional)),
                    AccountingPeriodId = period.Id,
                    Notes = request.Reason,
                    CreatedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required"),
                    PostedAt = now,
                    PostedByUserId = _currentUser.UserId,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                _db.Add(adjustment);
                await _db.SaveChangesAsync(ct);

                var inventoryAccountId = RequireAccountIdByCode(AccountCodes.VehicleInventory);
                var journalLines = new List<JournalLineSpec>();
                foreach (var delta in deltas.Where(d => d.DeltaOriginal != 0 || d.DeltaFunctional != 0))
                {
                    _db.Add(new CostAllocations
                    {
                        TenantId = tenantId,
                        CostDocumentId = costDocument.Id,
                        AllocationDocumentId = adjustment.Id,
                        CarId = delta.CarId,
                        OriginalAmount = FinancialPrecision.RoundAmount(delta.DeltaOriginal),
                        FunctionalAmount = FinancialPrecision.RoundAmount(delta.DeltaFunctional),
                        Method = CostAllocationsCalculator.Manual,
                        Notes = delta.Notes ?? request.Reason,
                    });

                    _db.Add(new VehicleCostComponents
                    {
                        TenantId = tenantId,
                        CarId = delta.CarId,
                        ComponentClass = 1,
                        SourceDocumentId = adjustment.Id,
                        CurrencyCode = costDocument.CurrencyCode,
                        OriginalAmount = FinancialPrecision.RoundAmount(delta.DeltaOriginal),
                        RecognitionRate = costDocument.RecognitionRate,
                        FunctionalAmount = FinancialPrecision.RoundAmount(delta.DeltaFunctional),
                        RecognizedAt = now,
                    });

                    // إعادة تصنيف: موجب = Dr مخزون، سالب = Cr مخزون — بلا نقد إطلاقاً (SC-28)
                    if (delta.DeltaFunctional > 0)
                    {
                        journalLines.Add(new JournalLineSpec(inventoryAccountId, delta.DeltaFunctional, 0, costDocument.CurrencyCode, delta.DeltaOriginal, delta.Notes ?? request.Reason, null, null, null, delta.CarId));
                    }
                    else
                    {
                        journalLines.Add(new JournalLineSpec(inventoryAccountId, 0, -delta.DeltaFunctional, costDocument.CurrencyCode, -delta.DeltaOriginal, delta.Notes ?? request.Reason, null, null, null, delta.CarId));
                    }
                }

                await _journals.CreateEntryAsync(
                    tenantId,
                    adjustment,
                    now,
                    "allocation adjustment on " + costDocument.DocNumber,
                    false,
                    null,
                    journalLines,
                    ct);

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return await GetAsync(adjustment.Id, cancellationToken);
    }

    public async Task<CostDocumentDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");
        var deltas = _db.Set<CostAllocations>()
            .Where(a => a.AllocationDocumentId == documentId)
            .OrderBy(a => a.Id)
            .ToList()
            .Select(a => new CostAllocationDto(a.Id, a.CarId, a.OriginalAmount, a.FunctionalAmount, a.Method, a.RatioValue, a.Notes))
            .ToList();

        return new CostDocumentDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            0,
            0,
            document.SupplierId,
            null,
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            document.Notes,
            0,
            deltas);
    }

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
