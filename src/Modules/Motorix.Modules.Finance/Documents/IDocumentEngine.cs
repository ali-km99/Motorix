using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Documents;

/// <summary>
/// محرك المستندات (07 §6): Draft → Posted → Reversed / (Reversed + Replacement).
/// المستندات المرحلة غير قابلة للتعديل/الحذف — التصحيح بعكس/بديل فقط.
/// </summary>
public interface IDocumentEngine
{
    Task<FinancialDocuments> CreateDraftAsync(FinancialDocuments draft, CancellationToken cancellationToken = default);

    Task<FinancialDocuments> PostAsync(long documentId, CancellationToken cancellationToken = default);

    Task<FinancialDocuments> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<FinancialDocuments> ReplaceAsync(long documentId, string reason, CancellationToken cancellationToken = default);
}
