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

namespace Motorix.Modules.Finance.Payments;

/// <summary>
/// تحصيلات العملاء (07 §4.2/§12 — OD-5/SC-46): حركة إن للخزينة بقيمة MWA ± فرق عملة محقق؛
/// القيد: Dr النقد / Cr العملاء — والإسناد للبيع أو للقسط لا يتجاوز المستحق (400).
/// </summary>
public sealed class CustomerPaymentService : ICustomerPaymentService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantProfile _tenantProfile;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;
    private readonly IDocumentEngine _documents;

    public CustomerPaymentService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ITenantProfile tenantProfile,
        IJournalBuilder journals,
        IDocumentNumbering numbering,
        IDocumentEngine documents)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _tenantProfile = tenantProfile;
        _journals = journals;
        _numbering = numbering;
        _documents = documents;
    }

    public async Task<CollectionDto> CollectAsync(CreateCollectionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var box = _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == request.CashboxId)
            ?? throw new NotFoundException("cashbox not found");
        if (request.Amount <= 0 || !FinancialPrecision.HasScale(request.Amount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("collection amount must be positive (4dp max)");
        }

        var applications = request.Applications?.ToList() ?? new List<PaymentApplicationSpec>();
        foreach (var application in applications)
        {
            ValidateApplication(application);
        }

        ValidateApplicationBounds(request.Amount, applications);

        var occurredAt = request.OccurredAt ?? _clock.UtcNow;
        FinancialDocuments document = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                await using var boxLock = await _db.AcquireLockAsync("cashbox:" + box.Id, ct);
                var mwaRate = box.CurrencyCode == _tenantProfile.FunctionalCurrencyCode ? 1 : CurrentMwaRate(box.Id);
                if (mwaRate <= 0)
                {
                    throw new AppValidationException("cashbox has no lots to value the collection");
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
                    CustomerId = request.CustomerId,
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

                AddInEntry(box, document, occurredAt, request.Notes);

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

                // القيد (07 §12): Dr النقد (MWA) / Cr العملاء (المحصَّل بالقيمة المحمَّلة + المقدَّم) ± فرق محقق
                var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                var customersAccountId = RequireAccountIdByCode(AccountCodes.Customers);
                var journalLines = new List<JournalLineSpec>
                {
                    new(cashAccountId, functional, 0, box.CurrencyCode, request.Amount, request.Notes, box.Id, null, request.CustomerId, null),
                };
                if (appliedFunctional > 0)
                {
                    journalLines.Add(new JournalLineSpec(customersAccountId, 0, appliedFunctional, box.CurrencyCode, FinancialPrecision.RoundAmount(applications.Sum(a => a.AppliedOriginal)), "collection at loaded value", null, null, request.CustomerId, null));
                }

                if (advanceFunctional > 0)
                {
                    journalLines.Add(new JournalLineSpec(customersAccountId, 0, advanceFunctional, box.CurrencyCode, advanceOriginal, "customer advance (IAS 21 — not remeasured)", null, null, request.CustomerId, null));
                }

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

                await _journals.CreateEntryAsync(
                    tenantId,
                    document,
                    occurredAt,
                    "customer collection " + document.DocNumber,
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

        var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");
        if (document.DocType != (int)DocType.Payment || document.CustomerId is null)
        {
            throw new AppValidationException("not a customer collection");
        }

        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }

        return await _documents.ReverseAsync(documentId, reason, cancellationToken) is FinancialDocuments reversal
            ? DocumentDto.From(reversal)
            : throw new NotFoundException("document not found");
    }

    public async Task<CollectionDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");
        var applications = _db.Set<PaymentApplications>()
            .Where(a => a.PaymentDocumentId == documentId)
            .OrderBy(a => a.Id)
            .ToList()
            .Select(a => new PaymentApplicationDto(a.Id, a.TargetDocumentId, a.TargetInstallmentId, a.AppliedOriginal, a.AppliedFunctional, a.Notes))
            .ToList();
        var appliedFunctional = FinancialPrecision.RoundAmount(applications.Sum(a => a.AppliedFunctional));
        var advanceFunctional = FinancialPrecision.RoundAmount(document.FunctionalAmount - appliedFunctional);

        return new CollectionDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            document.CustomerId ?? 0,
            _db.Set<CashboxEntries>().Where(e => e.DocumentId == documentId).Select(e => e.CashboxId).FirstOrDefault(),
            document.CurrencyCode,
            document.OriginalAmount,
            document.FunctionalAmount,
            FinancialPrecision.RoundAmount(document.FunctionalAmount - appliedFunctional - advanceFunctional),
            appliedFunctional,
            advanceFunctional,
            applications);
    }

    private void ValidateApplication(PaymentApplicationSpec application)
    {
        var target = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == application.TargetDocumentId);
        if (target is null || target.Status != (int)DocumentStatus.Posted || target.DocType != (int)DocType.Sale)
        {
            throw new AppValidationException("collection target must be a posted sale (SC-46)");
        }

        if (application.AppliedOriginal <= 0 || application.AppliedFunctional <= 0
            || !FinancialPrecision.HasScale(application.AppliedOriginal, FinancialPrecision.AmountScale)
            || !FinancialPrecision.HasScale(application.AppliedFunctional, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("applied amounts must be positive (4dp max)");
        }

        if (application.TargetInstallmentId.HasValue)
        {
            var installment = _db.Set<InstallmentSchedules>().FirstOrDefault(i => i.Id == application.TargetInstallmentId.Value);
            if (installment is null || installment.TargetDocumentId != application.TargetDocumentId)
            {
                throw new AppValidationException("installment does not belong to the target sale");
            }

            var outstanding = FinancialPrecision.RoundAmount(installment.FunctionalAmount - InstallmentPaid(installment.Id));
            if (application.AppliedFunctional > outstanding)
            {
                throw new AppValidationException("application exceeds installment outstanding (400)");
            }
        }
        else
        {
            var outstanding = FinancialPrecision.RoundAmount(target.FunctionalAmount - SalePaid(target.Id));
            if (application.AppliedFunctional > outstanding)
            {
                throw new AppValidationException("application exceeds sale outstanding (400)");
            }
        }
    }

    private static void ValidateApplicationBounds(decimal amount, IReadOnlyList<PaymentApplicationSpec> applications)
    {
        var appliedOriginal = FinancialPrecision.RoundAmount(applications.Sum(a => a.AppliedOriginal));
        if (appliedOriginal > FinancialPrecision.RoundAmount(amount))
        {
            throw new AppValidationException("sum of applications cannot exceed the collection amount (400)");
        }
    }

    private decimal SalePaid(long saleDocumentId) =>
        _db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == saleDocumentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;

    private decimal InstallmentPaid(long installmentId) =>
        _db.Set<PaymentApplications>()
            .Where(a => a.TargetInstallmentId == installmentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;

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

    private decimal CurrentMwaRate(long cashboxId)
    {
        var activeLots = _db.Set<CurrencyLots>()
            .Where(l => l.CashboxId == cashboxId && _db.Set<FinancialDocuments>().Any(d => d.Id == l.SourceDocumentId && d.Status != (int)DocumentStatus.Reversed))
            .ToList();
        return MwaCalculator.ComputeRate(activeLots);
    }

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
