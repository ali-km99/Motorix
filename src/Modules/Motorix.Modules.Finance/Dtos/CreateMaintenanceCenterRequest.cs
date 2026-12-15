namespace Motorix.Modules.Finance.Dtos;

/// <summary>طلب مركز صيانة — المورد اختياري (يُنشأ تلقائياً باسم المركز عند إغفاله) — 07 §7.</summary>
public sealed record CreateMaintenanceCenterRequest(
    string Name,
    string? Notes,
    long? SupplierId,
    IReadOnlyList<MaintenanceCenterPhoneSpec>? Phones);
