namespace Motorix.Modules.Finance.Dtos;

/// <summary>دلتا تعديل توزيع — سالبة مسموحة (المجموع صفر بالعملتين — 07 §6.3).</summary>
public sealed record AllocationAdjustmentSpec(
    long CarId,
    decimal DeltaOriginal,
    decimal DeltaFunctional,
    string? Notes);
