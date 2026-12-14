namespace Motorix.Modules.Finance.Dtos;

/// <summary>مورد (07 §4.1) — بيانات مرجعية لكل من له التزام.</summary>
public sealed record SupplierDto(
    long Id,
    string Name,
    string? Country,
    string? DefaultCurrencyCode,
    string? ContactPerson,
    string? Phone,
    string? Email,
    string? Notes,
    bool IsActive);
