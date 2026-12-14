namespace Motorix.Modules.Finance.Dtos;

/// <summary>تخصيص إضافي بعد الترحيل — تتبع اقتصادي فقط (لا مكوّن تكلفة — ملحق/07 §3.2).</summary>
public sealed record AddAllocationRequest(
    int TargetType,
    long? TargetCarId,
    long? TargetDocumentId,
    decimal Units,
    string? Notes);
