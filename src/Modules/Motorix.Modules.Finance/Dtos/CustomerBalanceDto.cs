namespace Motorix.Modules.Finance.Dtos;

/// <summary>رصيد عميل مشتق: التزامات (مبيعات) − تحصيلات — لا يُخزن أبداً.</summary>
public sealed record CustomerBalanceDto(
    long CustomerId,
    decimal ObligationsFunctional,
    decimal ReceivedFunctional,
    decimal RemainingFunctional);
