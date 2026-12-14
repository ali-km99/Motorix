namespace Motorix.Modules.Finance.Dtos;

public sealed record UpdateSupplierRequest(
    string Name,
    string? Country,
    string? DefaultCurrencyCode,
    string? ContactPerson,
    string? Phone,
    string? Email,
    string? Notes,
    bool IsActive);
