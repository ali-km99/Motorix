namespace Motorix.Modules.Finance.Dtos;

/// <summary>قبض/صرف: Direction (0 صادر / 1 وارد) + حساب المقابل صراحة + السعر للوارد الأجنبي.</summary>
public sealed record CashEntryRequest(
    int Direction,
    decimal Amount,
    decimal? Rate,
    long CounterAccountId,
    DateTime? OccurredAt,
    string? Notes);
