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

namespace Motorix.Modules.Finance.Cashboxes;

/// <summary>
/// عمليات الخزائن (07 §2/§3.3): كل عملية مالية = مستند مرحّل + حركات + لوتات + قيود في معاملة ذرية واحدة.
/// الرصيد مشتق من الحركات؛ MWA مشتق من لوتات الوارد (المصدر غير المُعكس)؛ اللوتات مراحل immutable.
/// </summary>
public sealed class CashboxService : ICashboxService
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

    public CashboxService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ICurrencyValidator currencies,
        ITenantProfile tenantProfile,
        IPeriodService periods,
        IJournalBuilder journals,
        IDocumentNumbering numbering)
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
    }

    public async Task<CashboxDto> CreateAsync(CreateCashboxRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new AppValidationException("cashbox name is required");
        }

        if (!_currencies.IsSupported(request.CurrencyCode))
        {
            throw new AppValidationException("unsupported currency: " + request.CurrencyCode);
        }
        if (!Enum.IsDefined(typeof(CashboxType), request.Type))
        {
            throw new AppValidationException("invalid cashbox type");
        }

        if (_db.Set<Entities.Cashboxes>().Any(c => c.Name == request.Name))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "cashbox name already used in this showroom");
        }

        var box = new Entities.Cashboxes
        {
            TenantId = tenantId,
            Name = request.Name,
            CurrencyCode = request.CurrencyCode.ToUpperInvariant(),
            Type = request.Type,
            IsActive = true,
            CachedBalance = 0,
            MwaBookRate = 0,
            CreatedAt = _clock.UtcNow,
        };
        _db.Add(box);
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(box);
    }

    public async Task<CashboxDto> UpdateAsync(long cashboxId, UpdateCashboxRequest request, CancellationToken cancellationToken = default)
    {
        var box = RequireCashbox(cashboxId);
        if (request.Name is not null && request.Name != box.Name)
        {
            if (_db.Set<Entities.Cashboxes>().Any(c => c.Name == request.Name && c.Id != box.Id))
            {
                throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "cashbox name already used in this showroom");
            }

            box.Name = request.Name;
        }

        if (request.IsActive.HasValue)
        {
            box.IsActive = request.IsActive.Value;
        }

        box.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(box);
    }

    public async Task<IReadOnlyList<CashboxDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return _db.Set<Entities.Cashboxes>().OrderBy(c => c.Name).ToList().Select(ToDto).ToList();
    }

    public async Task<DocumentDto> CreateOpeningBalanceAsync(OpeningBalanceRequest request, CancellationToken cancellationToken = default)
    {
        var box = RequireCashbox(request.CashboxId);
        ValidateAmount(request.Amount);
        ValidateRate(request.Rate, box, _tenantProfile.FunctionalCurrencyCode);
        var occurredAt = request.OccurredAt ?? _clock.UtcNow;

        FinancialDocuments document = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                // قفل الخزينة: تسلسل الحركات + الأمان ضد التزامن (قرار 2 — ملحق 9)
                await using var boxLock = await _db.AcquireLockAsync("cashbox:" + box.Id, ct);
                document = await CreatePostedDocumentAsync(box, DocType.OpeningBalance, request.Amount, request.Rate, request.Notes, ct);

                // حركة واردة + لوت بالسعر التاريخي (SC-03 — OD-4)
                await AddEntryAsync(box, document, CashboxEntryDirection.In, request.Amount, occurredAt, request.Notes, ct);
                await AddLotAsync(box, document, request.Amount, request.Rate, occurredAt, request.Notes, ct);

                // قيد: Dr النقد (1000) / Cr حقوق الملكية (3000) — 07 §12
                var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                var equityAccountId = RequireAccountIdByCode(AccountCodes.Equity);
                var book = MwaCalculator.BookValue(request.Amount, request.Rate);
                await _journals.CreateEntryAsync(
                    document.TenantId,
                    document,
                    occurredAt,
                    "opening balance " + box.Name,
                    false,
                    null,
                    new[]
                    {
                        new JournalLineSpec(cashAccountId, book, 0, box.CurrencyCode, request.Amount, request.Notes, box.Id, null, null, null),
                        new JournalLineSpec(equityAccountId, 0, book, box.CurrencyCode, request.Amount, request.Notes, null, null, null, null),
                    },
                    ct);

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return DocumentDto.From(document);
    }

    public async Task<DocumentDto> TransferAsync(TransferRequest request, CancellationToken cancellationToken = default)
    {
        var from = RequireCashbox(request.FromCashboxId);
        var to = RequireCashbox(request.ToCashboxId);
        ValidateAmount(request.Amount);
        var occurredAt = request.OccurredAt ?? _clock.UtcNow;

        if (from.Id == to.Id)
        {
            throw new AppValidationException("transfer requires two different cashboxes");
        }

        // بين عملتين ممنوع (SC-29 — القاعدة 14): التحويل للصرافة
        if (from.CurrencyCode != to.CurrencyCode)
        {
            throw new AppValidationException("cross-currency transfer is not allowed — record an exchange deal instead (SC-29)");
        }

        // قيمة التحويل بسعر MWA للمصدر (07 §2.2 — نقل بنفس BookRate)
        var rate = from.CurrencyCode == _tenantProfile.FunctionalCurrencyCode
            ? 1
            : CurrentMwaRate(from.Id);
        if (rate <= 0)
        {
            throw new AppValidationException("source cashbox has no lots to value the transfer");
        }

        FinancialDocuments document = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                // قفل الخزائنتين بالترتيب الصاعد — لا تسلسل متقاطع (قرار 2 — ملحق 9)
                var firstId = Math.Min(from.Id, to.Id);
                var secondId = Math.Max(from.Id, to.Id);
                await using var firstLock = await _db.AcquireLockAsync("cashbox:" + firstId, ct);
                await using var secondLock = await _db.AcquireLockAsync("cashbox:" + secondId, ct);

                // التحقق الحاسم من الرصيد داخل القفل/المعاملة — لا overdraft (قرار 2 — ملحق 9)
                if (DerivedBalance(from.Id, null) < request.Amount)
                {
                    throw new AppException(ErrorCodes.InsufficientBalance, HttpStatus.BadRequest, "insufficient balance in source cashbox (no overdraft)");
                }

                document = await CreatePostedDocumentAsync(from, DocType.Transfer, request.Amount, rate, request.Notes, ct);

                // حركتان مترابطتان (SC-04) مع CounterEntryId متبادل
                var outEntry = await AddEntryAsync(from, document, CashboxEntryDirection.Out, request.Amount, occurredAt, request.Notes, ct);
                var inEntry = await AddEntryAsync(to, document, CashboxEntryDirection.In, request.Amount, occurredAt, request.Notes, ct);
                outEntry.CounterEntryId = inEntry.Id;
                inEntry.CounterEntryId = outEntry.Id;

                // لوت في خزينة الوجهة بسعر المصدر نفسه
                await AddLotAsync(to, document, request.Amount, rate, occurredAt, "transfer from " + from.Name, ct);

                // قيد: Dr وجهة / Cr مصدر بالقيمة الدفترية — لا ربح ولا خسارة (SC-04)
                var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                var book = MwaCalculator.BookValue(request.Amount, rate);
                await _journals.CreateEntryAsync(
                    document.TenantId,
                    document,
                    occurredAt,
                    "transfer " + from.Name + " → " + to.Name,
                    false,
                    null,
                    new[]
                    {
                        new JournalLineSpec(cashAccountId, book, 0, from.CurrencyCode, request.Amount, request.Notes, to.Id, null, null, null),
                        new JournalLineSpec(cashAccountId, 0, book, from.CurrencyCode, request.Amount, request.Notes, from.Id, null, null, null),
                    },
                    ct);

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return DocumentDto.From(document);
    }

    public async Task<DocumentDto> CreateEntryAsync(long cashboxId, CashEntryRequest request, CancellationToken cancellationToken = default)
    {
        var box = RequireCashbox(cashboxId);
        ValidateAmount(request.Amount);
        var occurredAt = request.OccurredAt ?? _clock.UtcNow;
        if (!Enum.IsDefined(typeof(CashboxEntryDirection), request.Direction))
        {
            throw new AppValidationException("invalid entry direction");
        }

        var counterAccountId = request.CounterAccountId;
        _ = RequireAccountId(counterAccountId);
        var direction = (CashboxEntryDirection)request.Direction;

        FinancialDocuments document = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                // قفل الخزينة: تسلسل الحركات + الأمان ضد التزامن (قرار 2 — ملحق 9)
                await using var boxLock = await _db.AcquireLockAsync("cashbox:" + box.Id, ct);
                if (direction == CashboxEntryDirection.In)
                {
                    if (!request.Rate.HasValue)
                    {
                        throw new AppValidationException("rate is required for inflows");
                    }

                    ValidateRate(request.Rate.Value, box, _tenantProfile.FunctionalCurrencyCode);
                    var rate = request.Rate.Value;
                    document = await CreatePostedDocumentAsync(box, DocType.ManualJournal, request.Amount, rate, request.Notes, ct);

                    await AddEntryAsync(box, document, CashboxEntryDirection.In, request.Amount, occurredAt, request.Notes, ct);
                    await AddLotAsync(box, document, request.Amount, rate, occurredAt, request.Notes, ct);

                    // قيد: Dr النقد / Cr حساب المقابل — 07 §12
                    var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                    var book = MwaCalculator.BookValue(request.Amount, rate);
                    await _journals.CreateEntryAsync(
                        document.TenantId,
                        document,
                        occurredAt,
                        request.Notes ?? "cash in " + box.Name,
                        false,
                        null,
                        new[]
                        {
                            new JournalLineSpec(cashAccountId, book, 0, box.CurrencyCode, request.Amount, request.Notes, box.Id, null, null, null),
                            new JournalLineSpec(counterAccountId, 0, book, box.CurrencyCode, request.Amount, request.Notes, null, null, null, null),
                        },
                        ct);
                }
                else
                {
                    // التحقق الحاسم من الرصيد داخل القفل/المعاملة — لا overdraft (قرار 2 — ملحق 9)
                    if (DerivedBalance(box.Id, null) < request.Amount)
                    {
                        throw new AppException(ErrorCodes.InsufficientBalance, HttpStatus.BadRequest, "insufficient balance in cashbox (no overdraft)");
                    }

                    // المنصرف بقيمة MWA الدفترية (07 §12) — MWA موحد للخزينة (OD-4)
                    var rate = box.CurrencyCode == _tenantProfile.FunctionalCurrencyCode ? 1 : CurrentMwaRate(box.Id);
                    if (rate <= 0)
                    {
                        throw new AppValidationException("cashbox has no lots to value the outflow");
                    }

                    document = await CreatePostedDocumentAsync(box, DocType.ManualJournal, request.Amount, rate, request.Notes, ct);

                    await AddEntryAsync(box, document, CashboxEntryDirection.Out, request.Amount, occurredAt, request.Notes, ct);

                    // قيد: Dr حساب المقابل / Cr النقد (بقيمة MWA)
                    var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                    var book = MwaCalculator.BookValue(request.Amount, rate);
                    await _journals.CreateEntryAsync(
                        document.TenantId,
                        document,
                        occurredAt,
                        request.Notes ?? "cash out " + box.Name,
                        false,
                        null,
                        new[]
                        {
                            new JournalLineSpec(counterAccountId, book, 0, box.CurrencyCode, request.Amount, request.Notes, null, null, null, null),
                            new JournalLineSpec(cashAccountId, 0, book, box.CurrencyCode, request.Amount, request.Notes, box.Id, null, null, null),
                        },
                        ct);
                }

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return DocumentDto.From(document);
    }

    public async Task<BalanceDto> GetBalanceAsync(long cashboxId, DateTime? asOf, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var box = RequireCashbox(cashboxId);
        return new BalanceDto(box.Id, box.CurrencyCode, DerivedBalance(box.Id, asOf), box.CachedBalance, asOf);
    }

    public async Task<IReadOnlyList<CashboxEntryDto>> GetEntriesAsync(long cashboxId, DateTime? from, DateTime? to, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var box = RequireCashbox(cashboxId);
        var query = _db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id);
        if (from.HasValue)
        {
            query = query.Where(e => e.OccurredAt >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(e => e.OccurredAt <= to.Value);
        }

        return query
            .OrderBy(e => e.SequenceNo)
            .Select(e => new CashboxEntryDto(e.Id, e.CashboxId, e.DocumentId, e.Direction, e.Amount, e.CounterEntryId, e.SequenceNo, e.OccurredAt, e.Notes))
            .ToList();
    }

    public async Task<LotsResponse> GetLotsAsync(long cashboxId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var box = RequireCashbox(cashboxId);
        var lots = _db.Set<CurrencyLots>().Where(l => l.CashboxId == box.Id).OrderBy(l => l.LotDate).ThenBy(l => l.Id).ToList();
        var active = ActiveLots(box.Id);
        return new LotsResponse(
            box.Id,
            MwaCalculator.ComputeRate(active),
            active.Sum(l => l.UnitsReceived),
            active.Sum(l => l.BookCostFunctional),
            lots.Select(l => ToLotDto(l, IsSourceReversed(l))).ToList());
    }

    public async Task RebuildCacheAsync(long cashboxId, CancellationToken cancellationToken = default)
    {
        var box = RequireCashbox(cashboxId);
        box.CachedBalance = DerivedBalance(box.Id, null);
        box.MwaBookRate = MwaCalculator.ComputeRate(ActiveLots(box.Id));
        box.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0)
        {
            throw new AppValidationException("amount must be positive");
        }

        if (!FinancialPrecision.HasScale(amount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("amount exceeds 4 decimal places");
        }
    }

    private static void ValidateRate(decimal rate, Entities.Cashboxes box, string functionalCurrencyCode)
    {
        if (rate <= 0)
        {
            throw new AppValidationException("rate must be positive");
        }

        if (!FinancialPrecision.HasScale(rate, FinancialPrecision.RateScale))
        {
            throw new AppValidationException("rate exceeds 8 decimal places");
        }

        // صندوق بعملة وظيفية: السعر إجباري 1 (لا تقييم بالسعر)
        var functional = box.CurrencyCode == functionalCurrencyCode;
        if (functional && rate != 1)
        {
            throw new AppValidationException("functional-currency cashbox must use rate 1");
        }
    }

    private async Task<FinancialDocuments> CreatePostedDocumentAsync(
        Entities.Cashboxes box,
        DocType docType,
        decimal originalAmount,
        decimal rate,
        string? notes,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenantContext.RequireTenant();
        var now = _clock.UtcNow;
        var period = await _periods.ResolveOrCreateOpenAsync(tenantId, now, cancellationToken);
        var number = await _numbering.GetNextAsync(tenantId, docType, cancellationToken);
        var document = new FinancialDocuments
        {
            TenantId = tenantId,
            DocType = (int)docType,
            DocNumber = DocNumbers.Format(docType, number),
            DocDate = now,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = box.CurrencyCode,
            OriginalAmount = FinancialPrecision.RoundAmount(originalAmount),
            RecognitionRate = FinancialPrecision.RoundRate(rate),
            FunctionalAmount = MwaCalculator.BookValue(originalAmount, rate),
            AccountingPeriodId = period.Id,
            Notes = notes,
            CreatedByUserId = _currentUser.RequireUserId(),
            PostedAt = now,
            PostedByUserId = _currentUser.RequireUserId(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Add(document);
        await _db.SaveChangesAsync(cancellationToken);
        return document;
    }

    private async Task<CashboxEntries> AddEntryAsync(
        Entities.Cashboxes box,
        FinancialDocuments document,
        CashboxEntryDirection direction,
        decimal amount,
        DateTime occurredAt,
        string? notes,
        CancellationToken cancellationToken)
    {
        var maxSequence = _db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id).Select(e => (long?)e.SequenceNo).Max() ?? 0;
        var entry = new CashboxEntries
        {
            TenantId = document.TenantId,
            CashboxId = box.Id,
            DocumentId = document.Id,
            Direction = (int)direction,
            Amount = FinancialPrecision.RoundAmount(amount),
            SequenceNo = maxSequence + 1,
            OccurredAt = occurredAt,
            Notes = notes,
        };
        _db.Add(entry);

        // الكاش مشتق لكن يُحدَّث فورياً للمقارنة (SC-26)
        box.CachedBalance = FinancialPrecision.RoundAmount(
            box.CachedBalance + (direction == CashboxEntryDirection.In ? amount : -amount));
        box.UpdatedAt = _clock.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return entry;
    }

    private async Task AddLotAsync(Entities.Cashboxes box, FinancialDocuments document, decimal units, decimal rate, DateTime lotDate, string? notes, CancellationToken cancellationToken)
    {
        _db.Add(new CurrencyLots
        {
            TenantId = document.TenantId,
            CashboxId = box.Id,
            SourceDocumentId = document.Id,
            LotDate = lotDate,
            UnitsReceived = FinancialPrecision.RoundAmount(units),
            EffectiveRate = FinancialPrecision.RoundRate(rate),
            BookCostFunctional = MwaCalculator.BookValue(units, rate),
            Notes = notes,
        });
        await _db.SaveChangesAsync(cancellationToken);

        // MWA مشتق من اللوتات — يُعاد حسابه بعد حفظ اللوت الجديد
        box.MwaBookRate = MwaCalculator.ComputeRate(ActiveLots(box.Id));
        box.UpdatedAt = _clock.UtcNow;
    }

    private IReadOnlyList<CurrencyLots> ActiveLots(long cashboxId) =>
        _db.Set<CurrencyLots>()
            .Where(l => l.CashboxId == cashboxId && _db.Set<FinancialDocuments>().Any(d => d.Id == l.SourceDocumentId && d.Status != (int)DocumentStatus.Reversed))
            .ToList();

    private bool IsSourceReversed(CurrencyLots lot) =>
        _db.Set<FinancialDocuments>().Any(d => d.Id == lot.SourceDocumentId && d.Status == (int)DocumentStatus.Reversed);

    /// <summary>الرصيد مشتق: SUM(In) − SUM(Out) (07 §2.2 — SC-26).</summary>
    private decimal DerivedBalance(long cashboxId, DateTime? asOf)
    {
        var query = _db.Set<CashboxEntries>().Where(e => e.CashboxId == cashboxId);
        if (asOf.HasValue)
        {
            query = query.Where(e => e.OccurredAt <= asOf.Value);
        }

        var inflow = query.Where(e => e.Direction == (int)CashboxEntryDirection.In).Select(e => (decimal?)e.Amount).Sum() ?? 0;
        var outflow = query.Where(e => e.Direction == (int)CashboxEntryDirection.Out).Select(e => (decimal?)e.Amount).Sum() ?? 0;
        return FinancialPrecision.RoundAmount(inflow - outflow);
    }

    private decimal CurrentMwaRate(long cashboxId) => MwaCalculator.ComputeRate(ActiveLots(cashboxId));

    private Entities.Cashboxes RequireCashbox(long cashboxId) =>
        _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == cashboxId)
            ?? throw new NotFoundException("cashbox not found");

    private long RequireAccountId(long accountId)
    {
        if (!_db.Set<ChartOfAccounts>().Any(a => a.Id == accountId && a.IsActive))
        {
            throw new NotFoundException("account not found in chart of accounts");
        }

        return accountId;
    }

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);

    private static CashboxDto ToDto(Entities.Cashboxes box) =>
        new(box.Id, box.Name, box.CurrencyCode, box.Type, box.IsActive, box.CachedBalance, box.MwaBookRate);

    private static LotDto ToLotDto(CurrencyLots lot, bool sourceReversed) =>
        new(lot.Id, lot.CashboxId, lot.SourceDocumentId, lot.LotDate, lot.UnitsReceived, lot.EffectiveRate, lot.BookCostFunctional, sourceReversed, lot.Notes);
}
