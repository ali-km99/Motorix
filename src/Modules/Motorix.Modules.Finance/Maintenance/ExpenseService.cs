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
/// المصروفات التشغيلية (docs/10 §2.5): تصنيف + مبلغ/عملة — آجل على مورد أو فوري من خزينة،
/// Dr مصروف تشغيلي / Cr موردون أو نقد — **لا تدخل LandedCost إطلاقاً**.
/// </summary>
public sealed class ExpenseService : IExpenseService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantProfile _tenantProfile;
    private readonly IPeriodService _periods;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;
    private readonly IDocumentEngine _documents;

    public ExpenseService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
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
        _tenantProfile = tenantProfile;
        _periods = periods;
        _journals = journals;
        _numbering = numbering;
        _documents = documents;
    }

    public async Task<ExpenseCategoryDto> CreateCategoryAsync(CreateExpenseCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
        {
            throw new AppValidationException("category name required (max 200)");
        }

        if (_db.Set<ExpenseCategories>().Any(c => c.TenantId == tenantId && c.Name == request.Name))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "expense category already exists");
        }

        var category = new ExpenseCategories { TenantId = tenantId, Name = request.Name };
        _db.Add(category);
        await _db.SaveChangesAsync(cancellationToken);
        return new ExpenseCategoryDto(category.Id, category.Name);
    }

    public async Task<IReadOnlyList<ExpenseCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var tenantId = _tenantContext.RequireTenant();
        return _db.Set<ExpenseCategories>()
            .Where(c => c.TenantId == tenantId)
            .OrderBy(c => c.Id)
            .ToList()
            .Select(c => new ExpenseCategoryDto(c.Id, c.Name))
            .ToList();
    }

    public async Task<ExpenseDto> CreateAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (request.SupplierId.HasValue == request.CashboxId.HasValue)
        {
            throw new AppValidationException("expense requires exactly one of supplier (credit) or cashbox (immediate)");
        }

        if (request.OriginalAmount <= 0 || !FinancialPrecision.HasScale(request.OriginalAmount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("expense amount must be positive (4dp max)");
        }

        var category = _db.Set<ExpenseCategories>().FirstOrDefault(c => c.Id == request.CategoryId && c.TenantId == tenantId)
            ?? throw new NotFoundException("expense category not found");
        if (request.SupplierId.HasValue)
        {
            _ = _db.Set<Suppliers>().FirstOrDefault(s => s.Id == request.SupplierId.Value && s.IsActive)
                ?? throw new NotFoundException("supplier not found or inactive");
        }
        else
        {
            _ = _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == request.CashboxId!.Value)
                ?? throw new NotFoundException("cashbox not found");
        }

        var docDate = request.DocDate ?? _clock.UtcNow;
        var rate = ResolveRate(request.RecognitionRate, request.CurrencyCode, docDate);
        var document = new FinancialDocuments
        {
            DocType = (int)DocType.Expense,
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

        _db.Add(new ExpenseDetails
        {
            ExpenseDocumentId = document.Id,
            TenantId = tenantId,
            CategoryId = category.Id,
            Description = request.Description,
            CashboxId = request.CashboxId,
        });
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<ExpenseDto> PostAsync(long documentId, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.Expense)
        {
            throw new AppValidationException("not an expense document");
        }

        if (document.Status == (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already posted (SC-23)");
        }

        if (document.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only draft documents can be posted");
        }

        var details = _db.Set<ExpenseDetails>().FirstOrDefault(d => d.ExpenseDocumentId == documentId)
            ?? throw new NotFoundException("expense details not found");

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
                var expenseAccountId = RequireAccountIdByCode(AccountCodes.OperatingExpenses);
                journalLines.Add(new JournalLineSpec(expenseAccountId, document.FunctionalAmount, 0, document.CurrencyCode, document.OriginalAmount, details.Description ?? document.Notes, null, null, null, null));

                if (document.SupplierId.HasValue)
                {
                    var suppliersAccountId = RequireAccountIdByCode(AccountCodes.Suppliers);
                    journalLines.Add(new JournalLineSpec(suppliersAccountId, 0, document.FunctionalAmount, document.CurrencyCode, document.OriginalAmount, "expense obligation", null, document.SupplierId, null, null));
                }
                else
                {
                    // فوري: خروج نقدي بقيمة MWA ± فرق محقق — لا يدخل تكلفة أي سيارة
                    var box = _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == details.CashboxId)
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
                    "expense " + document.DocNumber,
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
        if (document.DocType != (int)DocType.Expense)
        {
            throw new AppValidationException("not an expense document");
        }

        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }

        if (_db.Set<PaymentApplications>().Any(a => a.TargetDocumentId == documentId))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "paid expense requires its payments reversed first");
        }

        var reversal = await _documents.ReverseAsync(documentId, reason, cancellationToken);
        return DocumentDto.From(reversal);
    }

    public async Task<ExpenseDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        var details = _db.Set<ExpenseDetails>().FirstOrDefault(d => d.ExpenseDocumentId == documentId)
            ?? throw new NotFoundException("expense details not found");
        var category = _db.Set<ExpenseCategories>().FirstOrDefault(c => c.Id == details.CategoryId);
        var paid = _db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == documentId
                && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;

        return new ExpenseDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            details.CategoryId,
            category?.Name ?? string.Empty,
            details.Description,
            document.SupplierId,
            details.CashboxId,
            document.CurrencyCode,
            document.OriginalAmount,
            document.RecognitionRate,
            document.FunctionalAmount,
            document.Notes,
            FinancialPrecision.RoundAmount(document.FunctionalAmount - paid));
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

        throw new AppValidationException("recognition rate required — record it in FxRates or document it on the expense");
    }

    private FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId && d.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("document not found");

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
