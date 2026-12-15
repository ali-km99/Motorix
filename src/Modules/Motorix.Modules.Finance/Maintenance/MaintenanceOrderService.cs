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

namespace Motorix.Modules.Finance.Maintenance;

/// <summary>
/// أوامر الصيانة ورسملتها (07 §7 — SC-19/20):
/// - Treatment=1 Capitalize (قبل البيع فقط): مكوّن CapitalizedMaintenance + Dr مخزون المركبات / Cr المركز.
/// - Treatment=0 Expense (الافتراضي): Dr مصروف صيانة / Cr المركز — لا مكوّن إطلاقاً.
/// - بعد البيع الرسملة مرفوضة 400 (لا رسملة على مخزون غير موجود).
/// - الالتزام للمركز (وجهه المالي مورد) وتسديده بمحرك الدفع الموحّد — **الدفعة لا تُنشئ تكلفة**.
/// </summary>
public sealed class MaintenanceOrderService : IMaintenanceOrderService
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

    public MaintenanceOrderService(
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

    public async Task<MaintenanceOrderDto> CreateAsync(CreateMaintenanceOrderRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (request.Treatment is < 0 or > 1)
        {
            throw new AppValidationException("invalid treatment (0 expense / 1 capitalize)");
        }

        if (string.IsNullOrWhiteSpace(request.IssueDescription))
        {
            throw new AppValidationException("issue description is required");
        }

        if (!_currencies.IsSupported(request.CurrencyCode))
        {
            throw new AppValidationException("unsupported maintenance currency");
        }

        if (request.OriginalAmount <= 0 || !FinancialPrecision.HasScale(request.OriginalAmount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("maintenance amount must be positive (4dp max)");
        }

        var center = RequireCenter(request.CenterId);

        // بعد البيع: رسملة مرفوضة — السيارة غادرت المخزون (07 §7 — 400 بعد البيع)
        if (request.Treatment == 1 && IsSold(request.CarId))
        {
            throw new AppValidationException("car already sold — capitalizing maintenance is forbidden after sale (07 §7 — 400)");
        }

        var docDate = request.DocDate ?? _clock.UtcNow;
        var rate = ResolveRate(request.RecognitionRate, request.CurrencyCode, docDate);
        var document = new FinancialDocuments
        {
            DocType = (int)DocType.MaintenanceOrder,
            DocDate = docDate,
            DueDate = request.DueDate,
            CurrencyCode = request.CurrencyCode,
            OriginalAmount = FinancialPrecision.RoundAmount(request.OriginalAmount),
            RecognitionRate = rate,
            FunctionalAmount = MwaCalculator.BookValue(request.OriginalAmount, rate),
            SupplierId = center.SupplierId,
            Notes = request.Notes,
        };
        document = await _documents.CreateDraftAsync(document, cancellationToken);

        _db.Add(new MaintenanceDetails
        {
            MaintenanceDocumentId = document.Id,
            TenantId = tenantId,
            CarId = request.CarId,
            MaintenanceCenterId = center.Id,
            IssueDescription = request.IssueDescription,
            Treatment = request.Treatment,
        });
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<MaintenanceOrderDto> PostAsync(long documentId, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.MaintenanceOrder)
        {
            throw new AppValidationException("not a maintenance order");
        }

        if (document.Status == (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already posted (SC-23)");
        }

        if (document.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only draft documents can be posted");
        }

        var details = _db.Set<MaintenanceDetails>().FirstOrDefault(d => d.MaintenanceDocumentId == documentId)
            ?? throw new NotFoundException("maintenance details not found");
        if (details.Treatment == 1 && IsSold(details.CarId))
        {
            throw new AppValidationException("car already sold — capitalizing maintenance is forbidden after sale (07 §7 — 400)");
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
                var suppliersAccountId = RequireAccountIdByCode(AccountCodes.Suppliers);
                if (details.Treatment == 1)
                {
                    // رأسمالي: مكوّن تكلفة + Dr مخزون المركبات (SC-19)
                    _db.Add(new VehicleCostComponents
                    {
                        TenantId = tenantId,
                        CarId = details.CarId,
                        ComponentClass = 2,
                        SourceDocumentId = document.Id,
                        CurrencyCode = document.CurrencyCode,
                        OriginalAmount = document.OriginalAmount,
                        RecognitionRate = document.RecognitionRate,
                        FunctionalAmount = document.FunctionalAmount,
                        RecognizedAt = document.PostedAt.Value,
                    });
                    var inventoryAccountId = RequireAccountIdByCode(AccountCodes.VehicleInventory);
                    journalLines.Add(new JournalLineSpec(inventoryAccountId, document.FunctionalAmount, 0, document.CurrencyCode, document.OriginalAmount, details.IssueDescription, null, null, null, details.CarId));
                }
                else
                {
                    // تشغيلي: Dr مصروف صيانة — لا يدخل LandedCost (SC-20)
                    var expenseAccountId = RequireAccountIdByCode(AccountCodes.OperatingExpenses);
                    journalLines.Add(new JournalLineSpec(expenseAccountId, document.FunctionalAmount, 0, document.CurrencyCode, document.OriginalAmount, details.IssueDescription, null, null, null, details.CarId));
                }

                // الالتزام للمركز (وجهه المالي — 07 §7)
                journalLines.Add(new JournalLineSpec(suppliersAccountId, 0, document.FunctionalAmount, document.CurrencyCode, document.OriginalAmount, "maintenance obligation", null, document.SupplierId, null, null));

                await _journals.CreateEntryAsync(
                    tenantId,
                    document,
                    document.DocDate,
                    "maintenance order " + document.DocNumber,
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
        if (document.DocType != (int)DocType.MaintenanceOrder)
        {
            throw new AppValidationException("not a maintenance order");
        }

        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }

        // مدفوع: الدفعات تُعكس أولاً — لا عكس يترك إسندات معلقة
        if (_db.Set<PaymentApplications>().Any(a => a.TargetDocumentId == documentId))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "paid maintenance order requires its payments reversed first");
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

    public async Task<MaintenanceOrderDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.MaintenanceOrder)
        {
            throw new AppValidationException("not a maintenance order");
        }

        var details = _db.Set<MaintenanceDetails>().FirstOrDefault(d => d.MaintenanceDocumentId == documentId)
            ?? throw new NotFoundException("maintenance details not found");

        // الحالات مشتقة من الإسندات (07 §7): غير مدفوع/جزئي/مدفوع
        var paid = _db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == documentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;
        var outstanding = FinancialPrecision.RoundAmount(document.FunctionalAmount - paid);
        var paymentState = outstanding <= 0 ? "paid" : paid > 0 ? "partial" : "unpaid";

        return new MaintenanceOrderDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            details.CarId,
            details.MaintenanceCenterId,
            details.IssueDescription,
            details.Treatment,
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            outstanding,
            paymentState,
            document.Notes);
    }

    private bool IsSold(long carId) =>
        _db.Set<SaleDetails>().Any(s => s.CarId == carId
            && _db.Set<FinancialDocuments>().Any(d => d.Id == s.SaleDocumentId && d.Status == (int)DocumentStatus.Posted));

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

        throw new AppValidationException("recognition rate required — record it in FxRates or document it on the maintenance order");
    }

    private MaintenanceCenters RequireCenter(long centerId) =>
        _db.Set<MaintenanceCenters>().FirstOrDefault(c => c.Id == centerId && c.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("maintenance center not found");

    private FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
