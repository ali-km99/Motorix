using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Modules.Finance.Documents;

/// <summary>
/// دورة حياة المستند المالي (07 §6):
/// - الترقيل يولّد الأثر المالي في معاملة ذرية واحدة (حركة/لوت/قيد) داخل فترة مفتوحة.
/// - العكس يولّد أثراً معكوساً مرئياً (لا حذف — SC-24)؛ لا عكس مرتين.
/// - البديل = عكس + مستند بديل يرتبط بـ ReplacedById.
/// تأثيرات الانعكاس/البديل تُشتق من آثار الأصل المخزَّنة (حركات + قيود) — انعكاس عام بلا حمولة.
/// </summary>
public sealed class DocumentEngine : IDocumentEngine
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IPeriodService _periods;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;

    public DocumentEngine(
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

    public async Task<FinancialDocuments> CreateDraftAsync(FinancialDocuments draft, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        draft.TenantId = tenantId;
        draft.Status = (int)DocumentStatus.Draft;
        draft.DocNumber = await NextDocNumberAsync(tenantId, (DocType)draft.DocType, cancellationToken);
        draft.CreatedByUserId = _currentUser.RequireUserId();
        draft.CreatedAt = _clock.UtcNow;
        draft.UpdatedAt = _clock.UtcNow;
        _db.Add(draft);
        await _db.SaveChangesAsync(cancellationToken);
        return draft;
    }

    public async Task<FinancialDocuments> PostAsync(long documentId, CancellationToken cancellationToken = default)
    {
        var doc = RequireDocument(documentId);
        if (doc.Status == (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already posted (SC-23)");
        }

        if (doc.Status != (int)DocumentStatus.Draft)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only draft documents can be posted");
        }

        // الترحيل في فترة مفتوحة فقط (BR-P1) — وتُثبت الفترة على المستند (OD-2/OD-3)
        var period = await _periods.ResolveOrCreateOpenAsync(doc.TenantId, doc.DocDate, cancellationToken);
        doc.AccountingPeriodId = period.Id;

        // آثار مستندات الانعكاس/البديل تُشتق من الأصل المخزَّن
        var mirrorOf = doc.ReversalOfId.HasValue
            ? RequireDocument(doc.ReversalOfId.Value)
            : _db.Set<FinancialDocuments>().FirstOrDefault(x => x.ReplacedById == doc.Id && x.TenantId == doc.TenantId);

        if (mirrorOf is not null)
        {
            // البديل (ReplacedById) يعكس أثر الأصل ثم يعيد تطبيقه؛ الانعكاس وحده يصفّر
            var isReplacement = !doc.ReversalOfId.HasValue;
            await MirrorEffectsAsync(doc, mirrorOf, isReplacement, cancellationToken);
        }
        else
        {
            // مستند جديد بلا أصل: آثاره المولَّدة تُنشأ عبر الخدمات المخصصة (المراحل اللاحقة تضيفها)
            // لا يُسمح بترقيل مستند بلا أثر — القاعدة: كل ترحيل يولّد حركات/قيود
            throw new AppValidationException("no effect generator for this document — use typed endpoints");
        }

        doc.Status = (int)DocumentStatus.Posted;
        doc.PostedAt = _clock.UtcNow;
        doc.PostedByUserId = _currentUser.RequireUserId();
        doc.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return doc;
    }

    public async Task<FinancialDocuments> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var original = RequireDocument(documentId);
        EnsurePosted(original);
        EnsureNotReversed(original);

        var reversal = await CreateReversalDraftAsync(original, reason, cancellationToken);
        await PostAsync(reversal.Id, cancellationToken);

        original.Status = (int)DocumentStatus.Reversed;
        original.CorrectionReason = reason;
        original.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return reversal;
    }

    public async Task<FinancialDocuments> ReplaceAsync(long documentId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var original = RequireDocument(documentId);
        EnsurePosted(original);
        EnsureNotReversed(original);

        var replacement = await CreateReplacementDraftAsync(original, reason, cancellationToken);

        // المؤشر الخلفي قبل الترقيل — محرك الترقيل يشتق آثار البديل من الأصل عبر ReplacedById
        original.ReplacedById = replacement.Id;
        original.CorrectionReason = reason;
        original.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await PostAsync(replacement.Id, cancellationToken);

        original.Status = (int)DocumentStatus.Reversed;
        await _db.SaveChangesAsync(cancellationToken);
        return replacement;
    }

    private async Task<FinancialDocuments> CreateReversalDraftAsync(FinancialDocuments original, string reason, CancellationToken cancellationToken)
    {
        var reversal = CloneHeader(original);
        reversal.ReversalOfId = original.Id;
        reversal.CorrectionReason = reason;
        return await CreateDraftAsync(reversal, cancellationToken);
    }

    private async Task<FinancialDocuments> CreateReplacementDraftAsync(FinancialDocuments original, string reason, CancellationToken cancellationToken)
    {
        var replacement = CloneHeader(original);
        replacement.CorrectionReason = reason;
        return await CreateDraftAsync(replacement, cancellationToken);
    }

    private FinancialDocuments CloneHeader(FinancialDocuments original) => new()
    {
        DocType = original.DocType,
        DocDate = _clock.UtcNow,
        CurrencyCode = original.CurrencyCode,
        OriginalAmount = original.OriginalAmount,
        RecognitionRate = original.RecognitionRate,
        FunctionalAmount = original.FunctionalAmount,
        SupplierId = original.SupplierId,
        CustomerId = original.CustomerId,
        IdempotencyKey = original.IdempotencyKey,
        Notes = original.Notes,
    };

    /// <summary>انعكاس عام: حركات معاكسة + قيد معكوس (Dr↔Cr) من آثار الأصل — الأصل يبقى ظاهراً.</summary>
    private async Task MirrorEffectsAsync(FinancialDocuments reversal, FinancialDocuments original, bool reapplyEffects, CancellationToken cancellationToken)
    {
        var tenantId = reversal.TenantId;

        // 1) حركات الخزينة المعاكسة
        var originalEntries = _db.Set<CashboxEntries>()
            .Where(e => e.DocumentId == original.Id && e.TenantId == tenantId)
            .OrderBy(e => e.SequenceNo)
            .ToList();
        var nextSequence = new Dictionary<long, long>();
        foreach (var entry in originalEntries)
        {
            if (!nextSequence.TryGetValue(entry.CashboxId, out var sequenceNo))
            {
                sequenceNo = await NextSequenceAsync(entry.CashboxId, cancellationToken);
            }

            nextSequence[entry.CashboxId] = sequenceNo + 1;
            _db.Add(new CashboxEntries
            {
                TenantId = tenantId,
                CashboxId = entry.CashboxId,
                DocumentId = reversal.Id,
                Direction = entry.Direction == (int)CashboxEntryDirection.In
                    ? (int)CashboxEntryDirection.Out
                    : (int)CashboxEntryDirection.In,
                Amount = entry.Amount,
                CounterEntryId = entry.Id,
                SequenceNo = sequenceNo,
                OccurredAt = _clock.UtcNow,
                Notes = "reversal of entry " + entry.Id,
            });

            if (reapplyEffects)
            {
                // إعادة تطبيق أثر الأصل على البديل (التصحيح = صفر الأصل + أثر مصحّح)
                nextSequence[entry.CashboxId] = sequenceNo + 2;
                _db.Add(new CashboxEntries
                {
                    TenantId = tenantId,
                    CashboxId = entry.CashboxId,
                    DocumentId = reversal.Id,
                    Direction = entry.Direction,
                    Amount = entry.Amount,
                    SequenceNo = sequenceNo + 1,
                    OccurredAt = _clock.UtcNow,
                    Notes = "replacement re-apply of entry " + entry.Id,
                });
            }
        }

        if (reapplyEffects)
        {
            // إعادة تطبيق اللوتات على البديل — وإلا تفقد قيم MWA بعد استبعاد لوتات الأصل المُعكس
            var originalLots = _db.Set<CurrencyLots>()
                .Where(l => l.SourceDocumentId == original.Id && l.TenantId == tenantId)
                .OrderBy(l => l.LotDate)
                .ToList();
            foreach (var lot in originalLots)
            {
                _db.Add(new CurrencyLots
                {
                    TenantId = tenantId,
                    CashboxId = lot.CashboxId,
                    SourceDocumentId = reversal.Id,
                    LotDate = lot.LotDate,
                    UnitsReceived = lot.UnitsReceived,
                    EffectiveRate = lot.EffectiveRate,
                    BookCostFunctional = lot.BookCostFunctional,
                    Notes = "replacement re-apply of lot " + lot.Id,
                });
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        // 2) قيود معاكسة (Dr↔Cr) لكل قيد في الأصل
        var originalJournalEntries = _db.Set<JournalEntries>()
            .Where(j => j.DocumentId == original.Id && j.TenantId == tenantId)
            .OrderBy(j => j.EntryNumber)
            .ToList();
        foreach (var journalEntry in originalJournalEntries)
        {
            var originalLines = _db.Set<JournalLines>()
                .Where(l => l.EntryId == journalEntry.Id && l.TenantId == tenantId)
                .OrderBy(l => l.LineNo)
                .ToList();

            // قيد العكس: Dr↔Cr من الأصل
            var lines = originalLines
                .Select(l => new JournalLineSpec(
                    l.AccountId,
                    l.Credit,
                    l.Debit,
                    l.CurrencyCode,
                    l.OriginalAmount,
                    "reversal: " + (l.Memo ?? string.Empty),
                    l.CashboxId,
                    l.SupplierId,
                    l.CustomerId,
                    l.CarId))
                .ToList();

            await _journals.CreateEntryAsync(
                tenantId,
                reversal,
                _clock.UtcNow,
                "reversal of entry " + journalEntry.EntryNumber,
                true,
                journalEntry.Id,
                lines,
                cancellationToken);

            if (reapplyEffects)
            {
                // إعادة التطبيق بنفس اتجاه الأصل
                var reapplied = originalLines
                    .Select(l => new JournalLineSpec(
                        l.AccountId,
                        l.Debit,
                        l.Credit,
                        l.CurrencyCode,
                        l.OriginalAmount,
                        l.Memo,
                        l.CashboxId,
                        l.SupplierId,
                        l.CustomerId,
                        l.CarId))
                    .ToList();

                await _journals.CreateEntryAsync(
                    tenantId,
                    reversal,
                    _clock.UtcNow,
                    "replacement re-apply of entry " + journalEntry.EntryNumber,
                    false,
                    journalEntry.Id,
                    reapplied,
                    cancellationToken);
            }
        }
    }

    private async Task<long> NextSequenceAsync(long cashboxId, CancellationToken cancellationToken)
    {
        var max = _db.Set<CashboxEntries>()
            .Where(e => e.CashboxId == cashboxId)
            .Select(e => (long?)e.SequenceNo)
            .Max() ?? 0;
        await Task.CompletedTask;
        return max + 1;
    }

    private async Task<string> NextDocNumberAsync(long tenantId, DocType docType, CancellationToken cancellationToken)
    {
        var number = await _numbering.GetNextAsync(tenantId, docType, cancellationToken);
        return DocNumbers.Format(docType, number);
    }

    private FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == documentId)
            ?? throw new NotFoundException("document not found");

    private static void EnsurePosted(FinancialDocuments doc)
    {
        if (doc.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "only posted documents can be corrected");
        }
    }

    private void EnsureNotReversed(FinancialDocuments doc)
    {
        if (doc.Status == (int)DocumentStatus.Reversed
            || _db.Set<FinancialDocuments>().Any(d => d.ReversalOfId == doc.Id && d.TenantId == doc.TenantId))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "document already reversed — no double reversal");
        }
    }
}
