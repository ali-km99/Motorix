namespace Motorix.Modules.Finance.Dtos;

/// <summary>عرض تحصيل عميل.</summary>
public sealed record CollectionDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long CustomerId,
    long CashboxId,
    string CurrencyCode,
    decimal Amount,
    decimal FunctionalAmount,
    decimal RealizedFx,
    decimal AppliedFunctional,
    decimal AdvanceFunctional,
    IReadOnlyList<PaymentApplicationDto> Applications);
