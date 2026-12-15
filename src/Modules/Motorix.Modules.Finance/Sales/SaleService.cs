using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Costs;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Modules.Finance.Sales;

/// <summary>
/// المبيعات (07 §8 — SC-21/46):
/// - بيع سيارة واحدة: snapshot COGS = LandedCost وقت الترحيل وGrossProfit = الإيراد − COGS
///   (تاريخيان — لا يتحركان أبداً بعده — SC-45).
/// - فوري (خزينة In) أو آجل (Dr العملاء) أو بأقساط (InstallmentSchedules — OD-5).
/// - القيد: Dr نقد/عملاء + Cr إيرادات المبيعات — و Dr COGS / Cr مخزون المركبات.
/// </summary>
public sealed class SaleService : ISaleService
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

    public SaleService(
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

    public async Task<SaleDto> CreateAsync(CreateSaleRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (!_currencies.IsSupported(request.CurrencyCode))
        {
            throw new AppValidationException("unsupported sale currency");
        }

        if (request.OriginalAmount <= 0 || !FinancialPrecision.HasScale(request.OriginalAmount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("sale amount must be positive (4dp max)");
        }

        if (request.CashboxId.HasValue)
        {
            _ = _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == request.CashboxId.Value)
                ?? throw new NotFoundException("cashbox not found");
        }

        // بيع واحد لكل سيارة — والبيع على مباعة مرفوض
        if (IsSold(request.CarId))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "car already sold");
        }

        var docDate = request.DocDate ?? _clock.UtcNow;
        var rate = ResolveRate(request.RecognitionRate, request.CurrencyCode, docDate);
        var document = new FinancialDocuments
        {
            DocType = (int)DocType.Sale,
            DocDate = docDate,
            DueDate = request.DueDate,
            CurrencyCode = request.CurrencyCode,
            OriginalAmount = FinancialPrecision.RoundAmount(request.OriginalAmount),
            RecognitionRate = rate,
            FunctionalAmount = MwaCalculator.BookValue(request.OriginalAmount, rate),
            CustomerId = request.CustomerId,
            Notes = request.Notes,
        };
        document = await _documents.CreateDraftAsync(document, cancellationToken);

        // ربط السيارة منذ المسودة (IX_SD_Car) — القيم تُؤخذ عند الترحيل ثم تتجمد
        _db.Add(new SaleDetails
        {
            SaleDocumentId = document.Id,
            TenantId = tenantId,
            CarId = request.CarId,
            CogsSnapshot = 0,
            GrossProfitSnapshot = 0,
        });

        var installments = request.Installments?.ToList() ?? new List<SaleInstallmentSpec>();
        if (installments.Count > 0)
        {
            foreach (var installment in installments)
            {
                if (installment.OriginalAmount <= 0 || !FinancialPrecision.HasScale(installment.OriginalAmount, FinancialPrecision.AmountScale))
                {
                    throw new AppValidationException("installment amount must be positive (4dp max)");
                }
            }

            // أقساط OD-5: مجموع الأقساط = مبلغ البيع بالعملتين (أكبر باقٍ 4dp)
            if (FinancialPrecision.RoundAmount(installments.Sum(i => i.OriginalAmount)) != document.OriginalAmount)
            {
                throw new AppValidationException("installments must sum to the sale amount");
            }

            var functionals = CostAllocationsCalculator.Distribute(
                document.FunctionalAmount,
                installments.Select(i => FinancialPrecision.RoundAmount(i.OriginalAmount)).ToList());
            for (var i = 0; i < installments.Count; i++)
            {
                _db.Add(new InstallmentSchedules
                {
                    TenantId = tenantId,
                    TargetDocumentId = document.Id,
                    LineNo = i + 1,
                    DueDate = installments[i].DueDate,
                    OriginalAmount = FinancialPrecision.RoundAmount(installments[i].OriginalAmount),
                    FunctionalAmount = functionals[i],
                    Notes = installments[i].Notes,
                });
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<SaleDto> PostAsync(long documentId, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.Sale)
        {
            throw new AppValidationException("not a sale document");
        }

        if (document.Status == (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already posted (SC-23)");
        }

        if (document.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only draft documents can be posted");
        }

        var details = _db.Set<SaleDetails>().FirstOrDefault(s => s.SaleDocumentId == documentId)
            ?? throw new NotFoundException("sale details not found");

        // snapshot عند الترحيل: COGS = LandedCost التاريخي للسيارة (07 §8.2)
        var cogsSnapshot = FinancialPrecision.RoundAmount(_db.Set<VehicleCostComponents>()
            .Where(c => c.CarId == details.CarId && !c.IsReversed && (c.ComponentClass == 0 || c.ComponentClass == 1 || c.ComponentClass == 2 || c.ComponentClass == 3 || c.ComponentClass == 4))
            .Select(c => (decimal?)c.FunctionalAmount)
            .Sum() ?? 0);
        var grossProfitSnapshot = FinancialPrecision.RoundAmount(document.FunctionalAmount - cogsSnapshot);

        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                var period = await _periods.ResolveOrCreateOpenAsync(tenantId, document.DocDate, ct);
                document.AccountingPeriodId = period.Id;
                document.Status = (int)DocumentStatus.Posted;
                document.PostedAt = _clock.UtcNow;
                document.PostedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required");
                document.UpdatedAt = _clock.UtcNow;

                // القيم التاريخية تُؤخذ مرة واحدة عند الترحيل ثم تتجمد (SC-45)
                details.CogsSnapshot = cogsSnapshot;
                details.GrossProfitSnapshot = grossProfitSnapshot;

                var journalLines = new List<JournalLineSpec>();
                var revenueAccountId = RequireAccountIdByCode(AccountCodes.SalesRevenue);
                if (document.CustomerId.HasValue)
                {
                    // آجل/أقساط: Dr العملاء (الإيراد) — الديون مشتقة من الإسندات (OD-5)
                    var customersAccountId = RequireAccountIdByCode(AccountCodes.Customers);
                    journalLines.Add(new JournalLineSpec(customersAccountId, document.FunctionalAmount, 0, document.CurrencyCode, document.OriginalAmount, "sale receivable", null, null, document.CustomerId, null));
                }
                else
                {
                    // فوري: حركة إن للخزينة بسعر العملية — لا MWA ولا لوت مخصص هنا
                    var box = _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == RequireCashboxId(documentId))
                        ?? throw new NotFoundException("cashbox not found");
                    var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                    journalLines.Add(new JournalLineSpec(cashAccountId, document.FunctionalAmount, 0, box.CurrencyCode, document.OriginalAmount, document.Notes, box.Id, null, null, null));
                    AddInEntry(box, document, document.DocDate, document.Notes);
                }

                journalLines.Add(new JournalLineSpec(revenueAccountId, 0, document.FunctionalAmount, document.CurrencyCode, document.OriginalAmount, "sale revenue", null, null, document.CustomerId, null));

                // جهة COGS: Dr تكلفة البضاعة المباعة / Cr مخزون المركبات (07 §12)
                if (cogsSnapshot != 0)
                {
                    var cogsAccountId = RequireAccountIdByCode(AccountCodes.Cogs);
                    var inventoryAccountId = RequireAccountIdByCode(AccountCodes.VehicleInventory);
                    journalLines.Add(new JournalLineSpec(cogsAccountId, cogsSnapshot, 0, document.CurrencyCode, 0, "COGS snapshot (historical)", null, null, null, details.CarId));
                    journalLines.Add(new JournalLineSpec(inventoryAccountId, 0, cogsSnapshot, document.CurrencyCode, 0, "COGS snapshot (historical)", null, null, null, details.CarId));
                }

                await _journals.CreateEntryAsync(
                    tenantId,
                    document,
                    document.DocDate,
                    "sale " + document.DocNumber,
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
        if (document.DocType != (int)DocType.Sale)
        {
            throw new AppValidationException("not a sale document");
        }

        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }

        if (_db.Set<PaymentApplications>().Any(a => a.TargetDocumentId == documentId
            || (a.TargetInstallmentId.HasValue && _db.Set<InstallmentSchedules>().Any(i => i.Id == a.TargetInstallmentId.Value && i.TargetDocumentId == documentId))))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "collected sale requires its collections reversed first");
        }

        FinancialDocuments reversal = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                reversal = await _documents.ReverseAsync(documentId, reason, ct);

                // صف التفاصيل يزول مع البيع المعاكس لإتاحة إعادة البيع (IX_SD_Car) —
                // القيم التاريخية محفوظة في قيود البيع ومعاكسته (لا تعديل أبداً للقيم).
                foreach (var detail in _db.Set<SaleDetails>().Where(s => s.SaleDocumentId == documentId).ToList())
                {
                    _db.Remove(detail);
                }

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);
        return DocumentDto.From(reversal);
    }

    public async Task<SaleDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.Sale)
        {
            throw new AppValidationException("not a sale document");
        }

        var details = _db.Set<SaleDetails>().FirstOrDefault(s => s.SaleDocumentId == documentId);

        var installmentDtos = new List<SaleInstallmentDto>();
        foreach (var installment in _db.Set<InstallmentSchedules>().Where(i => i.TargetDocumentId == documentId).OrderBy(i => i.LineNo).ToList())
        {
            var paid = InstallmentPaid(installment.Id);
            installmentDtos.Add(new SaleInstallmentDto(
                installment.Id,
                installment.LineNo,
                installment.DueDate,
                installment.OriginalAmount,
                installment.FunctionalAmount,
                paid,
                FinancialPrecision.RoundAmount(installment.FunctionalAmount - paid),
                installment.Notes));
        }

        var paidTotal = _db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == documentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;
        var outstanding = FinancialPrecision.RoundAmount(document.FunctionalAmount - paidTotal);
        var paymentState = outstanding <= 0 ? "paid" : paidTotal > 0 ? "partial" : "unpaid";

        return new SaleDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            details?.CarId ?? 0,
            document.CustomerId ?? 0,
            RequireCashboxId(documentId),
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            details?.CogsSnapshot ?? 0,
            details?.GrossProfitSnapshot ?? 0,
            outstanding,
            paymentState,
            document.Notes,
            installmentDtos);
    }

    private bool IsSold(long carId) =>
        _db.Set<SaleDetails>().Any(s => s.CarId == carId
            && _db.Set<FinancialDocuments>().Any(d => d.Id == s.SaleDocumentId && d.Status != (int)DocumentStatus.Reversed && d.Status != (int)DocumentStatus.Draft));

    private void AddInEntry(Entities.Cashboxes box, FinancialDocuments document, DateTime occurredAt, string? notes)
    {
        var maxSequence = _db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id).Select(e => (long?)e.SequenceNo).Max() ?? 0;
        _db.Add(new CashboxEntries
        {
            TenantId = document.TenantId,
            CashboxId = box.Id,
            DocumentId = document.Id,
            Direction = (int)CashboxEntryDirection.In,
            Amount = document.OriginalAmount,
            SequenceNo = maxSequence + 1,
            OccurredAt = occurredAt,
            Notes = notes,
        });
        box.CachedBalance = FinancialPrecision.RoundAmount(box.CachedBalance + document.OriginalAmount);
        box.UpdatedAt = _clock.UtcNow;
    }

    private long? RequireCashboxId(long documentId) =>
        _db.Set<CashboxEntries>().Where(e => e.DocumentId == documentId).Select(e => (long?)e.CashboxId).FirstOrDefault();

    private decimal InstallmentPaid(long installmentId) =>
        _db.Set<PaymentApplications>()
            .Where(a => a.TargetInstallmentId == installmentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;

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

        throw new AppValidationException("recognition rate required — record it in FxRates or document it on the sale");
    }

    private FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
