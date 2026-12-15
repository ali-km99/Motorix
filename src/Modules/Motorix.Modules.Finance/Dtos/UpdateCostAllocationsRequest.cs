namespace Motorix.Modules.Finance.Dtos;

/// <summary>ضبط التوزيعات قبل الترحيل — المجموع = مبلغ المستند بالعملتين (400 بخلافه — SC-27).</summary>
public sealed record UpdateCostAllocationsRequest(
    int Method,
    IReadOnlyList<CostAllocationSpec> Allocations);
