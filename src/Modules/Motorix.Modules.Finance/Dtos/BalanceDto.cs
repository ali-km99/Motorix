namespace Motorix.Modules.Finance.Dtos;

/// <summary>الرصيد مشتق (SUM In − SUM Out) — CachedBalance للمقارنة فقط (SC-26).</summary>
public sealed record BalanceDto(
    long CashboxId,
    string CurrencyCode,
    decimal Balance,
    decimal CachedBalance,
    DateTime? AsOf);
