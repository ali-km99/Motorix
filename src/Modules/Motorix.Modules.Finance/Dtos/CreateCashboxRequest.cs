namespace Motorix.Modules.Finance.Dtos;

public sealed record CreateCashboxRequest(
    string Name,
    string CurrencyCode,
    int Type);
