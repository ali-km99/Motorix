namespace Motorix.Modules.Finance.Dtos;

public sealed record CreateSupplierRequest(
    string Name,
    string? Country,
    string? DefaultCurrencyCode,
    string? ContactPerson,
    string? Phone,
    string? Email,
    string? Notes);
