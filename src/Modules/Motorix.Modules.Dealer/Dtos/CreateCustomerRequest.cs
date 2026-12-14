namespace Motorix.Modules.Dealer.Dtos;

public sealed record CreateCustomerRequest(string Name, string Phone, string? Notes);
