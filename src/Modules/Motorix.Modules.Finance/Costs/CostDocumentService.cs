using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Modules.Finance.Costs;

/// <summary>
/// مستندات التكلفة المشتركة (07 §5 — SC-12..17/27):
/// - سعر المعاملة عند الاعتراف (FxRates أو موثق) — لا MWA ولا قيمة لوت (OD-4).
/// - التوزيع بسبع طرق، صفر مسموح، والمجموع = المستند بالعملتين (SC-27) بأكبر باقٍ 4dp.
/// - الترحيل الرأسمالي يولّد مكوّن AllocatedCost لكل سيارة (Dr مخزون / Cr موردون أو نقد)؛
///   التشغيلي يذهب لمصروف مباشرة بلا مكوّنات.
/// </summary>
public sealed class CostDocumentService : ICostDocumentService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyValidator _currencies;
    private readonly ITenantProfile _tenantProfile;
    private readonly IPeriodService _periods;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;
    private readonly IDocumentEngine _documents;

    public CostDocumentService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ICurrencyValidator currencies,
        ITenantProfile tenantProfile,
        IPeriodService periods,
        IJournalBuilder journals,
        IDocumentNumbering numbering,
        IDocumentEngine documents)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _currencies = currencies;
        _tenantProfile = tenantProfile;
        _periods = periods;
        _journals = journals;
        _numbering = numbering;
        _documents = documents;
    }

    public async Task<CostDocumentDto> CreateDraftAsync(CreateCostDocumentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (request.CostType is < 0 or > 8)
        {
            throw new AppValidationException("invalid cost type");
        }

        if (request.Treatment is < 0 or > 1)
        {
            throw new AppValidationException("invalid treatment (0 expense / 1 capitalize)");
        }

        if (request.SupplierId.HasValue == request.CashboxId.HasValue)
        {
            throw new AppValidationException("cost document requires exactly one of supplier (credit) or cashbox (immediate)");
        }

        if (!_currencies.IsSupported(request.CurrencyCode))
        {
            throw new AppValidationException("unsupported cost currency");
        }

        if (request.OriginalAmount <= 0 || !FinancialPrecision.HasScale(request.OriginalAmount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("cost amount must be positive (4dp max)");
        }

        if (request.SupplierId.HasValue)
        {
            _ = RequireSupplier(request.SupplierId.Value);
        }
        else
        {
            _ = RequireCashbox(request.CashboxId!.Value);
        }

        var docDate = request.DocDate ?? _clock.UtcNow;
        var rate = ResolveRate(request.RecognitionRate, request.CurrencyCode, docDate);
        var document = new FinancialDocuments
        {
            DocType = (int)DocType.CostDocument,
            DocDate = docDate,
            DueDate = request.DueDate,
            CurrencyCode = request.CurrencyCode,
            OriginalAmount = FinancialPrecision.RoundAmount(request.OriginalAmount),
            RecognitionRate = rate,
            FunctionalAmount = MwaCalculator.BookValue(request.OriginalAmount, rate),
            SupplierId = request.SupplierId,
            Notes = request.Notes,
        };
        document = await _documents.CreateDraftAsync(document, cancellationToken);

        _db.Add(new CostDocumentDetails
        {
            CostDocumentId = document.Id,
            TenantId = tenantId,
            CostType = request.CostType,
            Treatment = request.Treatment,
            CashboxId = request.CashboxId,
        });
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<CostDocumentDto> UpdateAllocationsAsync(long documentId, UpdateCostAllocationsRequest request, CancellationToken cancellationToken = default)
    {
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.CostDocument)
        {
            throw new AppValidationException("not a cost document");
        }

        if (document.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "allocations can only change before posting (07 §5.3)");
        }

        if (request.Method is < CostAllocationsCalculator.Manual or > CostAllocationsCalculator.ByRatio)
        {
            throw new AppValidationException("invalid allocation method");
        }

        var specs = request.Allocations?.ToList() ?? new List<CostAllocationSpec>();
        if (specs.Count == 0)
        {
            throw new AppValidationException("allocation requires cars");
        }

        if (specs.Select(a => a.CarId).Distinct().Count() != specs.Count)
        {
            throw new AppValidationException("duplicate car in allocation");
        }

        var (originals, functionals, ratios) = ComputeShares(document, request.Method, specs);

        // تعديل المسودة حر — تُستبدل صفوف التوزيع بالكامل قبل الترحيل (07 §5.3-4)
        var existing = _db.Set<CostAllocations>().Where(a => a.CostDocumentId == documentId && a.AllocationDocumentId == documentId).ToList();
        foreach (var row in existing)
        {
            _db.Remove(row);
        }

        for (var i = 0; i < specs.Count; i++)
        {
            _db.Add(new CostAllocations
            {
                TenantId = document.TenantId,
                CostDocumentId = documentId,
                AllocationDocumentId = documentId,
                CarId = specs[i].CarId,
                OriginalAmount = originals[i],
                FunctionalAmount = functionals[i],
                Method = request.Method,
                RatioValue = ratios[i],
                Notes = specs[i].Notes,
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(documentId, cancellationToken);
    }

    public async Task<CostDocumentDto> PostAsync(long documentId, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.CostDocument)
        {
            throw new AppValidationException("not a cost document");
        }

        if (document.Status == (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already posted (SC-23)");
        }

        if (document.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only draft documents can be posted");
        }

        var details = _db.Set<CostDocumentDetails>().FirstOrDefault(d => d.CostDocumentId == documentId)
            ?? throw new NotFoundException("cost document details not found");
        var allocations = _db.Set<CostAllocations>()
            .Where(a => a.CostDocumentId == documentId && a.AllocationDocumentId == documentId)
            .OrderBy(a => a.Id)
            .ToList();

        if (details.Treatment == 1 && allocations.Count == 0)
        {
            throw new AppValidationException("capitalized cost requires allocations (07 §5)");
        }

        if (allocations.Count > 0)
        {
            EnsureAllocationTotals(document, allocations);
        }

        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                var period = await _periods.ResolveOrCreateOpenAsync(tenantId, document.DocDate, ct);
                document.AccountingPeriodId = period.Id;
                document.Status = (int)DocumentStatus.Posted;
                document.PostedAt = _clock.UtcNow;
                document.PostedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required");
                document.UpdatedAt = _clock.UtcNow;

                var journalLines = new List<JournalLineSpec>();
                if (details.Treatment == 1)
                {
                    // رأسمالي: مكوّن AllocatedCost لكل سيارة (صفر = صف بلا مكوّن — SC-13)
                    foreach (var allocation in allocations.Where(a => a.OriginalAmount != 0))
                    {
                        _db.Add(new VehicleCostComponents
                        {
                            TenantId = tenantId,
                            CarId = allocation.CarId,
                            ComponentClass = 1,
                            SourceDocumentId = document.Id,
                            CurrencyCode = document.CurrencyCode,
                            OriginalAmount = allocation.OriginalAmount,
                            RecognitionRate = document.RecognitionRate,
                            FunctionalAmount = allocation.FunctionalAmount,
                            RecognizedAt = document.PostedAt.Value,
                        });
                    }

                    var inventoryAccountId = RequireAccountIdByCode(AccountCodes.VehicleInventory);
                    foreach (var allocation in allocations.Where(a => a.FunctionalAmount != 0))
                    {
                        journalLines.Add(new JournalLineSpec(inventoryAccountId, allocation.FunctionalAmount, 0, document.CurrencyCode, allocation.OriginalAmount, allocation.Notes, null, null, null, allocation.CarId));
                    }
                }
                else
                {
                    // تشغيلي: مصروف مباشرة — لا يدخل LandedCost (07 §5.1)
                    var expenseAccountId = RequireAccountIdByCode(AccountCodes.OperatingExpenses);
                    journalLines.Add(new JournalLineSpec(expenseAccountId, document.FunctionalAmount, 0, document.CurrencyCode, document.OriginalAmount, document.Notes, null, null, null, null));
                }

                if (document.SupplierId.HasValue)
                {
                    // آجل: التزام مورد بالقيمة المحمَّلة (07 §12)
                    var suppliersAccountId = RequireAccountIdByCode(AccountCodes.Suppliers);
                    journalLines.Add(new JournalLineSpec(suppliersAccountId, 0, document.FunctionalAmount, document.CurrencyCode, document.OriginalAmount, "cost obligation", null, document.SupplierId, null, null));
                }
                else
                {
                    // فوري: خروج نقدي بقيمة MWA ± فرق محقق (07 §12 — لا يدخل تكلفة السيارة)
                    var box = RequireCashbox(RequireCashboxId(documentId));
                    await using var boxLock = await _db.AcquireLockAsync("cashbox:" + box.Id, ct);
                    if (DerivedBalance(box.Id) < document.OriginalAmount)
                    {
                        throw new AppException(ErrorCodes.InsufficientBalance, HttpStatus.BadRequest, "insufficient balance in cashbox (no overdraft)");
                    }

                    var mwaRate = box.CurrencyCode == _tenantProfile.FunctionalCurrencyCode ? 1 : CurrentMwaRate(box.Id);
                    if (mwaRate <= 0)
                    {
                        throw new AppValidationException("cashbox has no lots to value the outflow");
                    }

                    var cashBook = MwaCalculator.BookValue(document.OriginalAmount, mwaRate);
                    AddOutEntry(box, document, document.DocDate, document.Notes);
                    var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                    journalLines.Add(new JournalLineSpec(cashAccountId, 0, cashBook, box.CurrencyCode, document.OriginalAmount, document.Notes, box.Id, null, null, null));
                    var realizedFx = FinancialPrecision.RoundAmount(cashBook - document.FunctionalAmount);
                    if (realizedFx != 0)
                    {
                        var fxAccountId = RequireAccountIdByCode(AccountCodes.FxRealized);
                        if (realizedFx > 0)
                        {
                            journalLines.Add(new JournalLineSpec(fxAccountId, realizedFx, 0, box.CurrencyCode, 0, "realized FX (OD-4)", null, null, null, null));
                        }
                        else
                        {
                            journalLines.Add(new JournalLineSpec(fxAccountId, 0, -realizedFx, box.CurrencyCode, 0, "realized FX (OD-4)", null, null, null, null));
                        }
                    }
                }

                await _journals.CreateEntryAsync(
                    tenantId,
                    document,
                    document.DocDate,
                    "cost document " + document.DocNumber,
                    false,
                    null,
                    journalLines,
                    ct);

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return await GetAsync(documentId, cancellationToken);
    }

    public async Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.CostDocument)
        {
            throw new AppValidationException("not a cost document");
        }

        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }

        // مستند مدفوع: الدفعات تُعكس أولاً — لا عكس يترك إسندات معلقة
        if (_db.Set<PaymentApplications>().Any(a => a.TargetDocumentId == documentId))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "paid cost document requires its payments reversed first");
        }

        FinancialDocuments reversal = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                reversal = await _documents.ReverseAsync(documentId, reason, ct);
                var components = _db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == documentId && !c.IsReversed).ToList();
                foreach (var component in components)
                {
                    component.IsReversed = true;
                }

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);
        return DocumentDto.From(reversal);
    }

    public async Task<CostDocumentDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        var allocations = _db.Set<CostAllocations>()
            .Where(a => a.CostDocumentId == documentId && a.AllocationDocumentId == documentId)
            .OrderBy(a => a.Id)
            .ToList()
            .Select(a => new CostAllocationDto(a.Id, a.CarId, a.OriginalAmount, a.FunctionalAmount, a.Method, a.RatioValue, a.Notes))
            .ToList();
        var paid = _db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == documentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;

        return new CostDocumentDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            _db.Set<CostDocumentDetails>().Where(d => d.CostDocumentId == documentId).Select(d => d.CostType).FirstOrDefault(),
            _db.Set<CostDocumentDetails>().Where(d => d.CostDocumentId == documentId).Select(d => d.Treatment).FirstOrDefault(),
            document.SupplierId,
            document.SupplierId.HasValue ? null : RequireCashboxId(documentId),
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            document.Notes,
            FinancialPrecision.RoundAmount(document.FunctionalAmount - paid),
            allocations);
    }

    internal static void EnsureAllocationTotals(FinancialDocuments document, IReadOnlyList<CostAllocations> allocations)
    {
        var originalSum = FinancialPrecision.RoundAmount(allocations.Sum(a => a.OriginalAmount));
        var functionalSum = FinancialPrecision.RoundAmount(allocations.Sum(a => a.FunctionalAmount));
        if (originalSum != document.OriginalAmount || functionalSum != document.FunctionalAmount)
        {
            throw new AppValidationException("allocation total must equal the document amount in both currencies (SC-27)");
        }
    }

    internal (List<decimal> Originals, List<decimal> Functionals, List<decimal?> Ratios) ComputeShares(
        FinancialDocuments document,
        int method,
        IReadOnlyList<CostAllocationSpec> specs)
    {
        var weights = new List<decimal>();
        var ratios = new List<decimal?>();
        switch (method)
        {
            case CostAllocationsCalculator.Manual:
                foreach (var spec in specs)
                {
                    if (!spec.Amount.HasValue || spec.Amount.Value < 0 || !FinancialPrecision.HasScale(spec.Amount.Value, FinancialPrecision.AmountScale))
                    {
                        throw new AppValidationException("manual allocation requires non-negative amounts (4dp max)");
                    }

                    weights.Add(spec.Amount.Value);
                }

                if (FinancialPrecision.RoundAmount(weights.Sum()) != document.OriginalAmount)
                {
                    throw new AppValidationException("allocation total must equal the document amount in both currencies (SC-27)");
                }

                break;
            case CostAllocationsCalculator.ByPurchaseValue:
                // الأوزان = أساس الشراء لكل سيارة (مكوّنات PurchaseBase غير المعكوسة)
                foreach (var spec in specs)
                {
                    weights.Add(_db.Set<VehicleCostComponents>()
                        .Where(c => c.CarId == spec.CarId && c.ComponentClass == 0 && !c.IsReversed)
                        .Select(c => (decimal?)c.FunctionalAmount)
                        .Sum() ?? 0);
                }

                if (weights.Sum() <= 0)
                {
                    throw new AppValidationException("by-purchase-value allocation requires purchase bases on the cars");
                }

                break;
            case CostAllocationsCalculator.Equal:
                for (var i = 0; i < specs.Count; i++)
                {
                    weights.Add(1m);
                }

                break;
            default:
                foreach (var spec in specs)
                {
                    weights.Add(method == CostAllocationsCalculator.ByRatio ? (spec.Ratio ?? -1) : (spec.Weight ?? -1));
                }

                if (weights.Any(w => w < 0 || !FinancialPrecision.HasScale(w, 6)))
                {
                    throw new AppValidationException("allocation weights/ratios invalid for the selected method");
                }

                if (method == CostAllocationsCalculator.ByRatio && Math.Abs(weights.Sum() - 1m) > 0.000001m)
                {
                    throw new AppValidationException("ratios must sum to 1");
                }

                break;
        }

        var originals = method == CostAllocationsCalculator.Manual
            ? weights.Select(FinancialPrecision.RoundAmount).ToList()
            : CostAllocationsCalculator.Distribute(document.OriginalAmount, weights);
        var functionals = CostAllocationsCalculator.Distribute(document.FunctionalAmount, weights);
        var weightSum = weights.Sum();
        for (var i = 0; i < specs.Count; i++)
        {
            ratios.Add(weightSum == 0 ? null : Math.Round(weights[i] / weightSum, 6, MidpointRounding.AwayFromZero));
        }

        return (originals, functionals, ratios);
    }

    private decimal ResolveRate(decimal? requested, string currencyCode, DateTime docDate)
    {
        if (requested.HasValue)
        {
            if (requested.Value <= 0 || !FinancialPrecision.HasScale(requested.Value, FinancialPrecision.RateScale))
            {
                throw new AppValidationException("recognition rate invalid (8dp max, positive)");
            }

            return FinancialPrecision.RoundRate(requested.Value);
        }

        var historical = _db.Set<FxRates>()
            .Where(r => r.CurrencyCode == currencyCode && r.RateDate <= docDate)
            .OrderByDescending(r => r.RateDate)
            .Select(r => (decimal?)r.Rate)
            .FirstOrDefault();
        if (historical.HasValue)
        {
            return FinancialPrecision.RoundRate(historical.Value);
        }

        if (currencyCode == _tenantProfile.FunctionalCurrencyCode)
        {
            return 1;
        }

        throw new AppValidationException("recognition rate required — record it in FxRates or document it on the cost document");
    }

    private void AddOutEntry(Entities.Cashboxes box, FinancialDocuments document, DateTime occurredAt, string? notes)
    {
        var maxSequence = _db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id).Select(e => (long?)e.SequenceNo).Max() ?? 0;
        _db.Add(new CashboxEntries
        {
            TenantId = document.TenantId,
            CashboxId = box.Id,
            DocumentId = document.Id,
            Direction = (int)CashboxEntryDirection.Out,
            Amount = document.OriginalAmount,
            SequenceNo = maxSequence + 1,
            OccurredAt = occurredAt,
            Notes = notes,
        });
        box.CachedBalance = FinancialPrecision.RoundAmount(box.CachedBalance - document.OriginalAmount);
        box.UpdatedAt = _clock.UtcNow;
    }

    private decimal DerivedBalance(long cashboxId)
    {
        var inflow = _db.Set<CashboxEntries>().Where(e => e.CashboxId == cashboxId && e.Direction == (int)CashboxEntryDirection.In).Select(e => (decimal?)e.Amount).Sum() ?? 0;
        var outflow = _db.Set<CashboxEntries>().Where(e => e.CashboxId == cashboxId && e.Direction == (int)CashboxEntryDirection.Out).Select(e => (decimal?)e.Amount).Sum() ?? 0;
        return FinancialPrecision.RoundAmount(inflow - outflow);
    }

    private decimal CurrentMwaRate(long cashboxId)
    {
        var activeLots = _db.Set<CurrencyLots>()
            .Where(l => l.CashboxId == cashboxId && _db.Set<FinancialDocuments>().Any(d => d.Id == l.SourceDocumentId && d.Status != (int)DocumentStatus.Reversed))
            .ToList();
        return MwaCalculator.ComputeRate(activeLots);
    }

    private long RequireCashboxId(long documentId) =>
        _db.Set<CostDocumentDetails>().Where(d => d.CostDocumentId == documentId).Select(d => d.CashboxId).FirstOrDefault() ?? 0;

    private Entities.Suppliers RequireSupplier(long supplierId) =>
        _db.Set<Entities.Suppliers>().FirstOrDefault(s => s.Id == supplierId && s.IsActive)
            ?? throw new NotFoundException("supplier not found or inactive");

    private Entities.Cashboxes RequireCashbox(long cashboxId) =>
        _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == cashboxId)
            ?? throw new NotFoundException("cashbox not found");

    private FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
