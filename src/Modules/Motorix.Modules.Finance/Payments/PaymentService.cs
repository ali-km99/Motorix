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
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Modules.Finance.Payments;

/// <summary>
/// دفعات المورد (07 §4.2 + §12 — SC-11/18/22/30):
/// - الدفعة **تخفض الالتزام وتحرك الخزينة — ولا تنشئ أي تكلفة** (القاعدة المفروضة باختبار صريح).
/// - الخصم من الالتزام بالقيمة المحمَّلة (AppliedFunctional) والخروج النقدي بقيمة MWA الدفترية؛
///   الفرق = فرق عملة محقق (6200) في قيد مستقل — لا يمس تكلفة السيارة إطلاقاً (OD-4/SC-43).
/// - غير المسدَّد = دفعة مقدمة (بلا فاتورة مسموح — SC-52) ولا تُعاد تقييمها.
/// </summary>
public sealed class PaymentService : IPaymentService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantProfile _tenantProfile;
    private readonly ICurrencyValidator _currencies;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;
    private readonly IDocumentEngine _documents;

    public PaymentService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ITenantProfile tenantProfile,
        ICurrencyValidator currencies,
        IJournalBuilder journals,
        IDocumentNumbering numbering,
        IDocumentEngine documents)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _tenantProfile = tenantProfile;
        _currencies = currencies;
        _journals = journals;
        _numbering = numbering;
        _documents = documents;
    }

    public async Task<PaymentDto> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var supplier = RequireSupplier(request.SupplierId);
        var box = RequireCashbox(request.CashboxId);
        if (request.Amount <= 0 || !FinancialPrecision.HasScale(request.Amount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("payment amount must be positive (4dp max)");
        }

        var applications = request.Applications?.ToList() ?? new List<PaymentApplicationSpec>();
        foreach (var application in applications)
        {
            ValidateApplication(supplier, application);
        }

        ValidateApplicationBounds(request.Amount, applications);

        var occurredAt = request.OccurredAt ?? _clock.UtcNow;
        FinancialDocuments document = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                await using var boxLock = await _db.AcquireLockAsync("cashbox:" + box.Id, ct);
                if (DerivedBalance(box.Id) < request.Amount)
                {
                    throw new AppException(ErrorCodes.InsufficientBalance, HttpStatus.BadRequest, "insufficient balance in cashbox (no overdraft)");
                }

                var mwaRate = box.CurrencyCode == _tenantProfile.FunctionalCurrencyCode ? 1 : CurrentMwaRate(box.Id);
                if (mwaRate <= 0)
                {
                    throw new AppValidationException("cashbox has no lots to value the payment");
                }

                var functional = MwaCalculator.BookValue(request.Amount, mwaRate);
                var appliedFunctional = FinancialPrecision.RoundAmount(applications.Sum(a => a.AppliedFunctional));
                var advanceOriginal = FinancialPrecision.RoundAmount(request.Amount - applications.Sum(a => a.AppliedOriginal));
                var advanceFunctional = MwaCalculator.BookValue(advanceOriginal, mwaRate);
                var realizedFx = FinancialPrecision.RoundAmount(functional - appliedFunctional - advanceFunctional);

                document = new FinancialDocuments
                {
                    TenantId = tenantId,
                    DocType = (int)DocType.Payment,
                    DocDate = occurredAt,
                    Status = (int)DocumentStatus.Posted,
                    CurrencyCode = box.CurrencyCode,
                    OriginalAmount = FinancialPrecision.RoundAmount(request.Amount),
                    RecognitionRate = FinancialPrecision.RoundRate(mwaRate),
                    FunctionalAmount = functional,
                    SupplierId = supplier.Id,
                    Notes = request.Notes,
                    CreatedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required"),
                    PostedAt = _clock.UtcNow,
                    PostedByUserId = _currentUser.UserId,
                    CreatedAt = _clock.UtcNow,
                    UpdatedAt = _clock.UtcNow,
                };
                var number = await _numbering.GetNextAsync(tenantId, DocType.Payment, ct);
                document.DocNumber = DocNumbers.Format(DocType.Payment, number);
                _db.Add(document);
                await _db.SaveChangesAsync(ct);

                AddEntry(box, document, occurredAt, request.Notes);

                foreach (var application in applications)
                {
                    _db.Add(new PaymentApplications
                    {
                        TenantId = tenantId,
                        PaymentDocumentId = document.Id,
                        TargetDocumentId = application.TargetDocumentId,
                        TargetInstallmentId = application.TargetInstallmentId,
                        AppliedOriginal = FinancialPrecision.RoundAmount(application.AppliedOriginal),
                        AppliedFunctional = FinancialPrecision.RoundAmount(application.AppliedFunctional),
                        Notes = application.Notes,
                    });
                }

                // القيد (07 §12): Dr الموردون (المسدَّد بالقيمة المحمَّلة + المقدَّم) / Cr النقد (MWA) ± فرق محقق
                var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                var suppliersAccountId = RequireAccountIdByCode(AccountCodes.Suppliers);
                var journalLines = new List<JournalLineSpec>
                {
                    new(cashAccountId, 0, functional, box.CurrencyCode, request.Amount, request.Notes, box.Id, null, null, null),
                };
                if (appliedFunctional > 0)
                {
                    journalLines.Add(new JournalLineSpec(suppliersAccountId, appliedFunctional, 0, box.CurrencyCode, FinancialPrecision.RoundAmount(applications.Sum(a => a.AppliedOriginal)), "settlement at loaded value", null, supplier.Id, null, null));
                }

                if (advanceFunctional > 0)
                {
                    journalLines.Add(new JournalLineSpec(suppliersAccountId, advanceFunctional, 0, box.CurrencyCode, advanceOriginal, "supplier advance (IAS 21 — not revalued)", null, supplier.Id, null, null));
                }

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

                await _journals.CreateEntryAsync(
                    tenantId,
                    document,
                    occurredAt,
                    "supplier payment " + document.DocNumber,
                    false,
                    null,
                    journalLines,
                    ct);

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.Payment)
        {
            throw new AppValidationException("not a payment document");
        }

        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted payments can be reversed");
        }

        // الإسندات تُستبعد آلياً من الأرصدة المشتقة (الدفعات المعكوسة خارج الحساب — بلا حذف)
        var reversal = await _documents.ReverseAsync(documentId, reason, cancellationToken);
        return DocumentDto.From(reversal);
    }

    public async Task<PaymentDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        var applications = _db.Set<PaymentApplications>()
            .Where(a => a.PaymentDocumentId == documentId)
            .OrderBy(a => a.Id)
            .ToList()
            .Select(a => new PaymentApplicationDto(a.Id, a.TargetDocumentId, a.TargetInstallmentId, a.AppliedOriginal, a.AppliedFunctional, a.Notes))
            .ToList();
        var appliedFunctional = FinancialPrecision.RoundAmount(applications.Sum(a => a.AppliedFunctional));
        var advanceFunctional = FinancialPrecision.RoundAmount(document.FunctionalAmount - appliedFunctional - RealizedFx(document));
        var cashboxId = _db.Set<CashboxEntries>().Where(e => e.DocumentId == documentId).Select(e => (long?)e.CashboxId).FirstOrDefault() ?? 0;
        return new PaymentDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            document.SupplierId ?? 0,
            cashboxId,
            document.CurrencyCode,
            document.OriginalAmount,
            document.FunctionalAmount,
            RealizedFx(document),
            appliedFunctional,
            advanceFunctional,
            applications);
    }

    private decimal RealizedFx(FinancialDocuments document)
    {
        var entryIds = _db.Set<JournalEntries>()
            .Where(j => j.DocumentId == document.Id)
            .Select(j => j.Id)
            .ToList();
        var fxAccountId = _db.Set<ChartOfAccounts>()
            .Where(a => a.Code == AccountCodes.FxRealized)
            .Select(a => a.Id)
            .FirstOrDefault();
        var fxDelta = _db.Set<JournalLines>()
            .Where(l => entryIds.Contains(l.EntryId) && l.AccountId == fxAccountId)
            .Select(l => (decimal?)(l.Debit - l.Credit))
            .Sum() ?? 0;
        return FinancialPrecision.RoundAmount(fxDelta);
    }

    private void ValidateApplication(Entities.Suppliers supplier, PaymentApplicationSpec application)
    {
        if (application.AppliedOriginal <= 0 || application.AppliedFunctional <= 0
            || !FinancialPrecision.HasScale(application.AppliedOriginal, FinancialPrecision.AmountScale)
            || !FinancialPrecision.HasScale(application.AppliedFunctional, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("applied amounts must be positive (4dp max)");
        }

        var target = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == application.TargetDocumentId);
        if (target is null || target.Status != (int)DocumentStatus.Posted || !PurchasesLedger.ObligationDocTypes.Contains(target.DocType))
        {
            throw new AppValidationException("application target must be a posted obligation document");
        }

        if (target.SupplierId != supplier.Id)
        {
            throw new AppValidationException("application target belongs to a different supplier");
        }

        if (application.TargetInstallmentId.HasValue)
        {
            var installment = _db.Set<InstallmentSchedules>().FirstOrDefault(i => i.Id == application.TargetInstallmentId.Value);
            if (installment is null || installment.TargetDocumentId != target.Id)
            {
                throw new AppValidationException("installment does not belong to the target document");
            }
        }
    }

    private void ValidateApplicationBounds(decimal amount, List<PaymentApplicationSpec> applications)
    {
        if (applications.Sum(a => a.AppliedOriginal) > amount)
        {
            throw new AppValidationException("applications exceed the payment amount");
        }

        foreach (var group in applications.GroupBy(a => a.TargetDocumentId))
        {
            var outstanding = PurchasesLedger.OutstandingFunctional(_db, group.Key);
            if (group.Sum(a => a.AppliedFunctional) > outstanding)
            {
                throw new AppValidationException("applications exceed the obligation (SC-18)");
            }
        }

        foreach (var group in applications.Where(a => a.TargetInstallmentId.HasValue).GroupBy(a => a.TargetInstallmentId!.Value))
        {
            var outstanding = PurchasesLedger.OutstandingInstallmentFunctional(_db, group.Key);
            if (group.Sum(a => a.AppliedFunctional) > outstanding)
            {
                throw new AppValidationException("applications exceed the installment (OD-5)");
            }
        }
    }

    private void AddEntry(Entities.Cashboxes box, FinancialDocuments document, DateTime occurredAt, string? notes)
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
