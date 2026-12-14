using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Journals;

/// <summary>
/// قيود مولَّدة متوازنة لكل ترحيل (07 §9.1): ΣDebit = ΣCredit لكل قيد —
/// غير قابلة للتعديل؛ الانعكاس بقيد معكوس فقط. ترقيم القيود بسلسلة مستقلة.
/// </summary>
public sealed class JournalBuilder : IJournalBuilder
{
    /// <summary>سلسلة ترقيم القيود في DocumentCounters (ليست DocType).</summary>
    public const int JournalSeriesKey = 1000;

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly IDocumentNumbering _numbering;

    public JournalBuilder(IAppDbContext db, IClock clock, IDocumentNumbering numbering)
    {
        _db = db;
        _clock = clock;
        _numbering = numbering;
    }

    public async Task<JournalEntries> CreateEntryAsync(
        long tenantId,
        FinancialDocuments document,
        DateTime entryDate,
        string description,
        bool isReversal,
        long? reversalOfEntryId,
        IReadOnlyList<JournalLineSpec> lines,
        CancellationToken cancellationToken = default)
    {
        if (lines is null || lines.Count == 0)
        {
            throw new AppValidationException("journal entry requires lines");
        }

        var totalDebit = FinancialPrecision.RoundAmount(lines.Sum(l => l.Debit));
        var totalCredit = FinancialPrecision.RoundAmount(lines.Sum(l => l.Credit));
        if (totalDebit != totalCredit)
        {
            throw new AppException(ErrorCodes.ValidationError, HttpStatus.BadRequest, $"unbalanced journal: Dr {totalDebit} != Cr {totalCredit}");
        }

        if (lines.Any(l => l.Debit < 0 || l.Credit < 0 || (l.Debit > 0 && l.Credit > 0)))
        {
            throw new AppValidationException("each line must carry a single non-negative side");
        }

        var entry = new JournalEntries
        {
            TenantId = tenantId,
            EntryNumber = await _numbering.GetNextRawAsync(tenantId, JournalSeriesKey, cancellationToken),
            EntryDate = entryDate,
            DocumentId = document.Id,
            Description = description,
            IsReversal = isReversal,
            ReversalOfEntryId = reversalOfEntryId,
            CreatedAt = _clock.UtcNow,
        };
        _db.Add(entry);
        await _db.SaveChangesAsync(cancellationToken);

        var lineNo = 1;
        foreach (var line in lines)
        {
            _db.Add(new JournalLines
            {
                TenantId = tenantId,
                EntryId = entry.Id,
                LineNo = lineNo++,
                AccountId = line.AccountId,
                Debit = FinancialPrecision.RoundAmount(line.Debit),
                Credit = FinancialPrecision.RoundAmount(line.Credit),
                CurrencyCode = line.CurrencyCode,
                OriginalAmount = FinancialPrecision.RoundAmount(line.OriginalAmount),
                Memo = line.Memo,
                CashboxId = line.CashboxId,
                SupplierId = line.SupplierId,
                CustomerId = line.CustomerId,
                CarId = line.CarId,
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return entry;
    }
}
