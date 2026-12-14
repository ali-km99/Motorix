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

namespace Motorix.Modules.Finance.Purchases;

/// <summary>
/// فواتير الشراء (07 §4):
/// - سعر المعاملة عند الاعتراف (FxRates أو موثق يدوياً) — لا يُشتق من قيمة اللوت.
/// - الترحيل يولّد مكوّن «شراء أساسي» لكل سيارة + التزام المورد (Dr مخزون / Cr موردون).
/// - السداد لا يمس التكلفة إطلاقاً (07 §4.2) — التكلفة تُولد عند الترحيل مرة واحدة.
/// - التصحيح: عكس + بديل بسطور مصححة وإعادة إسند المدفوعات في نفس المعاملة (BR-R3).
/// </summary>
public sealed class PurchaseInvoiceService : IPurchaseInvoiceService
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

    public PurchaseInvoiceService(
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

    public async Task<PurchaseInvoiceDto> CreateDraftAsync(CreatePurchaseInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        ValidateRequest(request);
        var supplier = RequireSupplier(request.SupplierId);
        var docDate = request.DocDate ?? _clock.UtcNow;
        var lines = ResolveLines(request, docDate);

        var originalAmount = FinancialPrecision.RoundAmount(lines.Sum(l => l.OriginalAmount));
        var functionalAmount = FinancialPrecision.RoundAmount(lines.Sum(l => l.FunctionalAmount));
        var document = new FinancialDocuments
        {
            DocType = (int)DocType.PurchaseInvoice,
            DocDate = docDate,
            DueDate = request.DueDate,
            CurrencyCode = request.CurrencyCode,
            OriginalAmount = originalAmount,
            RecognitionRate = originalAmount == 0 ? 0 : FinancialPrecision.RoundRate(functionalAmount / originalAmount),
            FunctionalAmount = functionalAmount,
            SupplierId = supplier.Id,
            Notes = request.Notes,
        };
        document = await _documents.CreateDraftAsync(document, cancellationToken);

        foreach (var line in lines)
        {
            _db.Add(new PurchaseLines
            {
                TenantId = tenantId,
                PurchaseDocumentId = document.Id,
                CarId = line.CarId,
                Description = line.Description,
                OriginalAmount = line.OriginalAmount,
                RecognitionRate = line.RecognitionRate,
                FunctionalAmount = line.FunctionalAmount,
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<PurchaseInvoiceDto> PostAsync(long documentId, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.PurchaseInvoice)
        {
            throw new AppValidationException("not a purchase invoice");
        }

        if (document.Status == (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already posted (SC-23)");
        }

        if (document.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only draft documents can be posted");
        }

        var lines = _db.Set<PurchaseLines>().Where(l => l.PurchaseDocumentId == documentId).OrderBy(l => l.Id).ToList();
        if (lines.Count == 0)
        {
            throw new AppValidationException("purchase invoice requires lines");
        }

        await _db.ExecuteInTransactionAsync(
            async ct => await PostCoreAsync(documentId, ct),
            cancellationToken);

        return await GetAsync(documentId, cancellationToken);
    }

    /// <summary>قلب الترحيل بلا معاملة خارجية — تُستدعى ضمن معاملة البديل (لا تعشيش للمعاملات).</summary>
    /// <summary>قلب الترحيل بلا معاملة خارجية — تُستدعى ضمن معاملة البديل (لا تعشيش للمعاملات).</summary>
    private async Task PostCoreAsync(long documentId, CancellationToken cancellationToken)
    {
        var tenantId = _tenantContext.RequireTenant();
        var document = RequireDocument(documentId);
        var lines = _db.Set<PurchaseLines>().Where(l => l.PurchaseDocumentId == documentId).OrderBy(l => l.Id).ToList();
        var period = await _periods.ResolveOrCreateOpenAsync(tenantId, document.DocDate, cancellationToken);
        document.AccountingPeriodId = period.Id;
        document.Status = (int)DocumentStatus.Posted;
        document.PostedAt = _clock.UtcNow;
        document.PostedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required");
        document.UpdatedAt = _clock.UtcNow;

        // التكلفة تُولد هنا مرة واحدة: مكوّن «شراء أساسي» لكل سيارة (07 §4.2)
        foreach (var line in lines)
        {
            _db.Add(new VehicleCostComponents
            {
                TenantId = tenantId,
                CarId = line.CarId,
                ComponentClass = 0,
                SourceDocumentId = document.Id,
                CurrencyCode = document.CurrencyCode,
                OriginalAmount = line.OriginalAmount,
                RecognitionRate = line.RecognitionRate,
                FunctionalAmount = line.FunctionalAmount,
                RecognizedAt = document.PostedAt.Value,
            });
        }

        var inventoryAccountId = RequireAccountIdByCode(AccountCodes.VehicleInventory);
        var suppliersAccountId = RequireAccountIdByCode(AccountCodes.Suppliers);
        var journalLines = new List<JournalLineSpec>
        {
            new(suppliersAccountId, 0, document.FunctionalAmount, document.CurrencyCode, document.OriginalAmount, "supplier obligation", null, document.SupplierId, null, null),
        };
        foreach (var line in lines)
        {
            journalLines.Add(new JournalLineSpec(inventoryAccountId, line.FunctionalAmount, 0, document.CurrencyCode, line.OriginalAmount, line.Description, null, null, null, line.CarId));
        }

        await _journals.CreateEntryAsync(
            tenantId,
            document,
            document.DocDate,
            "purchase invoice " + document.DocNumber,
            false,
            null,
            journalLines,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var document = RequireDocument(documentId);
        EnsurePurchaseInvoice(document);
        EnsurePosted(document);

        // الفاتورة المدفوعة تُصحَّح بمسار البديل وإعادة الإسند — لا عكس مفرغ (BR-R3)
        if (_db.Set<PaymentApplications>().Any(a => a.TargetDocumentId == documentId))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "paid invoice requires the replacement flow with payment re-application (BR-R3)");
        }

        FinancialDocuments reversal = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                reversal = await _documents.ReverseAsync(documentId, reason, ct);
                MarkComponentsReversed(documentId, ct);
                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);
        return DocumentDto.From(reversal);
    }

    public async Task<PurchaseInvoiceDto> ReplaceAsync(long documentId, ReplacePurchaseInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var original = RequireDocument(documentId);
        EnsurePurchaseInvoice(original);
        EnsurePosted(original);
        var validationRequest = new CreatePurchaseInvoiceRequest(
            original.SupplierId ?? throw new AppValidationException("invoice requires a supplier"),
            original.CurrencyCode,
            _clock.UtcNow,
            request.DueDate,
            request.RecognitionRate,
            request.Notes,
            request.Lines);
        ValidateRequest(validationRequest);

        PurchaseInvoiceDto replacement = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                // 1) البديل بسطور مصححة (رقم مستند جديد)
                var draft = await CreateDraftAsync(validationRequest, ct);

                // 2) إعادة إسند المدفوعات للبديل في نفس المعاملة (BR-R3 — SC-34)
                var applications = _db.Set<PaymentApplications>().Where(a => a.TargetDocumentId == documentId).ToList();
                foreach (var application in applications)
                {
                    application.TargetDocumentId = draft.DocumentId;
                }

                // 3) عكس الأصل: التكلفة والالتزام معاً (07 §4.3)
                await _documents.ReverseAsync(documentId, request.Reason, ct);
                original.ReplacedById = draft.DocumentId;
                original.CorrectionReason = request.Reason;
                MarkComponentsReversed(documentId, ct);

                // 4) ترحيل البديل (مكوّنات + قيد جديد)
                await PostCoreAsync(draft.DocumentId, ct);
                replacement = await GetAsync(draft.DocumentId, ct);
                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);
        return replacement;
    }

    public async Task<PurchaseInvoiceDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        var lines = _db.Set<PurchaseLines>()
            .Where(l => l.PurchaseDocumentId == documentId)
            .OrderBy(l => l.Id)
            .ToList()
            .Select(l => new PurchaseLineDto(l.Id, l.CarId, l.Description, l.OriginalAmount, l.RecognitionRate, l.FunctionalAmount))
            .ToList();
        var paid = _db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == documentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;
        var outstanding = FinancialPrecision.RoundAmount(document.FunctionalAmount - paid);

        return new PurchaseInvoiceDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.DueDate,
            document.Status,
            document.SupplierId ?? 0,
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            document.Notes,
            FinancialPrecision.RoundAmount(paid),
            outstanding,
            lines);
    }

    /// <summary>سعر المعاملة عند الاعتراف: موثق في الطلب أولوية، ثم FxRates (آخر سعر ≤ التاريخ)، ثم 1 للعملة الوظيفية.</summary>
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

        throw new AppValidationException("recognition rate required — record it in FxRates or document it on the invoice");
    }

    private List<(long CarId, string? Description, decimal OriginalAmount, decimal RecognitionRate, decimal FunctionalAmount)> ResolveLines(
        CreatePurchaseInvoiceRequest request,
        DateTime docDate)
    {
        var result = new List<(long, string?, decimal, decimal, decimal)>();
        foreach (var line in request.Lines)
        {
            var rate = ResolveRate(line.RecognitionRate ?? request.RecognitionRate, request.CurrencyCode, docDate);
            result.Add((line.CarId, line.Description, FinancialPrecision.RoundAmount(line.OriginalAmount), rate, MwaCalculator.BookValue(line.OriginalAmount, rate)));
        }

        return result;
    }

    private void ValidateRequest(CreatePurchaseInvoiceRequest request)
    {
        if (!_currencies.IsSupported(request.CurrencyCode))
        {
            throw new AppValidationException("unsupported invoice currency");
        }

        if (request.RecognitionRate.HasValue && request.RecognitionRate.Value <= 0)
        {
            throw new AppValidationException("recognition rate must be positive");
        }

        if (request.Lines is null || request.Lines.Count == 0)
        {
            throw new AppValidationException("purchase invoice requires lines");
        }

        foreach (var line in request.Lines)
        {
            if (line.CarId <= 0)
            {
                throw new AppValidationException("purchase line requires a car id");
            }

            if (line.OriginalAmount < 0 || !FinancialPrecision.HasScale(line.OriginalAmount, FinancialPrecision.AmountScale))
            {
                throw new AppValidationException("line amount invalid (>= 0, 4dp max)");
            }
        }
    }

    private void MarkComponentsReversed(long documentId, CancellationToken cancellationToken)
    {
        var components = _db.Set<VehicleCostComponents>()
            .Where(c => c.SourceDocumentId == documentId && !c.IsReversed)
            .ToList();
        foreach (var component in components)
        {
            component.IsReversed = true;
        }

        _ = cancellationToken;
    }

    private void EnsurePurchaseInvoice(FinancialDocuments document)
    {
        if (document.DocType != (int)DocType.PurchaseInvoice)
        {
            throw new AppValidationException("not a purchase invoice");
        }
    }

    private void EnsurePosted(FinancialDocuments document)
    {
        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }
    }

    private Entities.Suppliers RequireSupplier(long supplierId) =>
        _db.Set<Entities.Suppliers>().FirstOrDefault(s => s.Id == supplierId && s.IsActive)
            ?? throw new NotFoundException("supplier not found or inactive");

    private FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
