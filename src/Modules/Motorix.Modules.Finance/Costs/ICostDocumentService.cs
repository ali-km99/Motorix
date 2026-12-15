using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Costs;

/// <summary>مستندات التكلفة المشتركة (07 §5) — توزيع على السيارات ثم ترحيل يولّد AllocatedCost.</summary>
public interface ICostDocumentService
{
    Task<CostDocumentDto> CreateDraftAsync(CreateCostDocumentRequest request, CancellationToken cancellationToken = default);

    Task<CostDocumentDto> UpdateAllocationsAsync(long documentId, UpdateCostAllocationsRequest request, CancellationToken cancellationToken = default);

    Task<CostDocumentDto> PostAsync(long documentId, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<CostDocumentDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
