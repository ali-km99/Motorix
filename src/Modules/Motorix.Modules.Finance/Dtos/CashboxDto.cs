namespace Motorix.Modules.Finance.Dtos;

/// <summary>خزينة (العملة ثابتة لا تتغير).</summary>
public sealed record CashboxDto(
    long Id,
    string Name,
    string CurrencyCode,
    int Type,
    bool IsActive,
    decimal CachedBalance,
    decimal MwaBookRate);
