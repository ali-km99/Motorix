namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// مستند AllocationAdjustment (§6.3 — SC-15/28): دلتا ± صفراً بعد الترحيل،
/// إعادة تصنيف بين السيارات — **صفر حركات خزينة**.
/// </summary>
public sealed record CreateAllocationAdjustmentRequest(
    long CostDocumentId,
    string Reason,
    IReadOnlyList<AllocationAdjustmentSpec> Deltas);
