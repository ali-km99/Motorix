using Motorix.Modules.Dealer.Entities;

namespace Motorix.Modules.Dealer.Dtos;

/// <summary>عميل المعرض.</summary>
public sealed record CustomerDto(long Id, string Name, string Phone, string? Notes)
{
    public static CustomerDto From(Entities.Customers customer) =>
        new(customer.Id, customer.Name, customer.Phone, customer.Notes);
}
