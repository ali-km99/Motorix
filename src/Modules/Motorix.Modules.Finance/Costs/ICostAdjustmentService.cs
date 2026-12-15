using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Costs;

/// <summary>تعديل التوزيع بعد الترحيل (07 §6.3) — AllocationAdjustment بدلتا ± صفراً وصفر حركات خزينة.</summary>
public interface ICostAdjustmentService
{
    Task<CostDocumentDto> CreateAsync(CreateAllocationAdjustmentRequest request, CancellationToken cancellationToken = default);

    Task<CostDocumentDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
