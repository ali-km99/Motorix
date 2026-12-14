namespace Motorix.Modules.Finance.Dtos;

public sealed record PaymentDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long SupplierId,
    long CashboxId,
    string CurrencyCode,
    decimal Amount,
    decimal FunctionalAmount,
    decimal RealizedFx,
    decimal AppliedFunctional,
    decimal AdvanceFunctional,
    IReadOnlyList<PaymentApplicationDto> Applications);
