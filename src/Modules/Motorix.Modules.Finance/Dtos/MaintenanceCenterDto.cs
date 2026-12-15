namespace Motorix.Modules.Finance.Dtos;

/// <summary>عرض مركز صيانة (الوجه المالي = المورد ذو الالتزام).</summary>
public sealed record MaintenanceCenterDto(
    long Id,
    string Name,
    string? Notes,
    long SupplierId,
    IReadOnlyList<MaintenanceCenterPhoneSpec> Phones);
