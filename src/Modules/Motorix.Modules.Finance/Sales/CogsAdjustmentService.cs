using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Modules.Finance.Sales;

/// <summary>
/// تعديل تكلفة ما بعد البيع (07 §8.4 — OD-3/SC-21/45):
/// **بوابة التحقق الستة إلزامية:** سبب + مرفق مؤيد + صلاحية CogsAdjust + فترة مفتوحة
/// + snapshot لا يتحرك + Audit Trail (المستخدم/التاريخ/السلسلة).
/// القيد: Dr COGS / Cr مورد أو نقد — لا يمر بالمخزون؛ مكوّن PostSale خارج LandedCost.
/// </summary>
public sealed class CogsAdjustmentService : ICogsAdjustmentService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantProfile _tenantProfile;
    private readonly IPeriodService _periods;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;

    public CogsAdjustmentService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ITenantProfile tenantProfile,
        IPeriodService periods,
        IJournalBuilder journals,
        IDocumentNumbering numbering)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _tenantProfile = tenantProfile;
        _periods = periods;
        _journals = journals;
        _numbering = numbering;
    }

    public async Task<CogsAdjustmentDto> CreateAsync(CreateCogsAdjustmentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();

        // شرط 3: صلاحية CogsAdjust خاصة (OD-3)
        if (!_currentUser.HasPermission(PermissionCatalog.CogsAdjust))
        {
            throw new ForbiddenException("CogsAdjust permission is required for post-sale cost adjustments (OD-3)");
        }

        // شرط 1: سبب إلزامي (OD-3)
        if (string.IsNullOrWhiteSpace(request.CorrectionReason))
        {
            throw new AppValidationException("correction reason is required (OD-3)");
        }

        // شرط 2: مرفق مؤيد إلزامي (OD-3)
        if (string.IsNullOrWhiteSpace(request.AttachmentUrl))
        {
            throw new AppValidationException("supporting attachment is required (OD-3)");
        }

        if ((request.SupplierId.HasValue == request.CashboxId.HasValue))
        {
            throw new AppValidationException("adjustment requires exactly one of supplier (credit) or cashbox (immediate)");
        }

        if (request.OriginalAmount <= 0 || !FinancialPrecision.HasScale(request.OriginalAmount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("adjustment amount must be positive (4dp max)");
        }

        var sale = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == request.SaleDocumentId && d.TenantId == tenantId)
            ?? throw new NotFoundException("sale not found");
        if (sale.DocType != (int)DocType.Sale || sale.Status != (int)DocumentStatus.Posted)
        {
            throw new AppValidationException("cogs adjustment requires a posted sale");
        }

        // شرط 4: snapshot التاريخي لا يتحرك أبداً — الأثر في مستند منفصل مرتبط (OD-3)
        var details = _db.Set<SaleDetails>().FirstOrDefault(s => s.SaleDocumentId == sale.Id)
            ?? throw new NotFoundException("sale details not found");

        var docDate = request.DocDate ?? _clock.UtcNow;
        var rate = ResolveRate(request.RecognitionRate, request.CurrencyCode, docDate);
        var userId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required");
        var document = new FinancialDocuments
        {
            TenantId = tenantId,
            DocType = (int)DocType.CogsAdjustment,
            DocDate = docDate,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = request.CurrencyCode,
            OriginalAmount = FinancialPrecision.RoundAmount(request.OriginalAmount),
            RecognitionRate = rate,
            FunctionalAmount = MwaCalculator.BookValue(request.OriginalAmount, rate),
            SupplierId = request.SupplierId,
            CorrectionReason = request.CorrectionReason,
            Notes = request.Notes,
            CreatedByUserId = userId,
            PostedAt = _clock.UtcNow,
            PostedByUserId = userId,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow,
        };

        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                // شرط 5: فترة مفتوحة (OD-3) — وإلا رفض
                var period = await _periods.ResolveOrCreateOpenAsync(tenantId, docDate, ct);
                document.AccountingPeriodId = period.Id;
                var number = await _numbering.GetNextAsync(tenantId, DocType.CogsAdjustment, ct);
                document.DocNumber = DocNumbers.Format(DocType.CogsAdjustment, number);
                _db.Add(document);
                await _db.SaveChangesAsync(ct);

                // شرط 6: Audit Trail — المرفق المؤيد + المستخدم + التاريخ + سلسلة المستندات (OD-3)
                _db.Add(new DocumentAttachments
                {
                    TenantId = tenantId,
                    DocumentId = document.Id,
                    FileUrl = request.AttachmentUrl,
                    Description = request.AttachmentDescription,
                    UploadedByUserId = userId,
                    CreatedAt = _clock.UtcNow,
                });

                // مكوّن PostSale — خارج LandedCost ويُعرض في «الربح المعدَّل» سطراً منفصلاً (07 §8.4)
                _db.Add(new VehicleCostComponents
                {
                    TenantId = tenantId,
                    CarId = details.CarId,
                    ComponentClass = 5,
                    SourceDocumentId = document.Id,
                    CurrencyCode = document.CurrencyCode,
                    OriginalAmount = document.OriginalAmount,
                    RecognitionRate = document.RecognitionRate,
                    FunctionalAmount = document.FunctionalAmount,
                    RecognizedAt = document.PostedAt.Value,
                });

                // القيد (07 §12): Dr COGS / Cr موردون أو نقد — لا يمر بالمخزون
                var journalLines = new List<JournalLineSpec>();
                var cogsAccountId = RequireAccountIdByCode(AccountCodes.Cogs);
                journalLines.Add(new JournalLineSpec(cogsAccountId, document.FunctionalAmount, 0, document.CurrencyCode, document.OriginalAmount, request.CorrectionReason, null, null, null, details.CarId));
                if (document.SupplierId.HasValue)
                {
                    var suppliersAccountId = RequireAccountIdByCode(AccountCodes.Suppliers);
                    journalLines.Add(new JournalLineSpec(suppliersAccountId, 0, document.FunctionalAmount, document.CurrencyCode, document.OriginalAmount, "post-sale cost obligation", null, document.SupplierId, null, null));
                }
                else
                {
                    var box = _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == request.CashboxId)
                        ?? throw new NotFoundException("cashbox not found");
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
                    AddOutEntry(box, document, docDate, request.Notes);
                    var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                    journalLines.Add(new JournalLineSpec(cashAccountId, 0, cashBook, box.CurrencyCode, document.OriginalAmount, request.Notes, box.Id, null, null, null));
                    var realizedFx = FinancialPrecision.RoundAmount(cashBook - document.FunctionalAmount);
                    if (realizedFx != 0)
                    {
                        var fxAccountId = RequireAccountIdByCode(AccountCodes.FxRealized);
                        if (realizedFx > 0)
                        {
                            journalLines.Add(new JournalLineSpec(fxAccountId, realizedFx, 0, box.CurrencyCode, 0, "realized FX", null, null, null, null));
                        }
                        else
                        {
                            journalLines.Add(new JournalLineSpec(fxAccountId, 0, -realizedFx, box.CurrencyCode, 0, "realized FX", null, null, null, null));
                        }
                    }
                }

                await _journals.CreateEntryAsync(
                    tenantId,
                    document,
                    docDate,
                    "COGS adjustment on sale " + sale.DocNumber,
                    false,
                    null,
                    journalLines,
                    ct);

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<CogsAdjustmentDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");
        var carId = _db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == documentId).Select(c => c.CarId).FirstOrDefault();
        var saleDetail = _db.Set<SaleDetails>().FirstOrDefault(s => s.CarId == carId
            && _db.Set<FinancialDocuments>().Any(d => d.Id == s.SaleDocumentId && d.Status == (int)DocumentStatus.Posted));
        var attachment = _db.Set<DocumentAttachments>().Where(a => a.DocumentId == documentId).OrderBy(a => a.Id).FirstOrDefault();

        return new CogsAdjustmentDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            saleDetail?.SaleDocumentId ?? 0,
            carId,
            document.CorrectionReason ?? string.Empty,
            attachment?.FileUrl ?? string.Empty,
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            document.SupplierId,
            _db.Set<CashboxEntries>().Where(e => e.DocumentId == documentId).Select(e => (long?)e.CashboxId).FirstOrDefault(),
            document.Notes);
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

        throw new AppValidationException("recognition rate required — record it in FxRates or document it on the adjustment");
    }

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
