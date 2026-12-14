using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Journals;

/// <summary>إنشاء قيود متوازنة مولَّدة لكل ترحيل (07 §9.1).</summary>
public interface IJournalBuilder
{
    Task<JournalEntries> CreateEntryAsync(
        long tenantId,
        FinancialDocuments document,
        DateTime entryDate,
        string description,
        bool isReversal,
        long? reversalOfEntryId,
        IReadOnlyList<JournalLineSpec> lines,
        CancellationToken cancellationToken = default);
}
