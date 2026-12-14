namespace Motorix.Modules.Finance.Dtos;

/// <summary>عملية صرافة (عرض كامل — التفاصيل + التخصيصات).</summary>
public sealed record ExchangeDealDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long PaidCashboxId,
    long ReceivedCashboxId,
    string PaidCurrencyCode,
    string ReceivedCurrencyCode,
    decimal PaidAmount,
    decimal ReceivedAmount,
    decimal EffectiveRate,
    decimal? ReferenceRate,
    decimal CommissionAmount,
    string? CommissionCurrencyCode,
    int CommissionPaymentMethod,
    int CommissionTreatment,
    string? CapitalizeJustification,
    string? CounterpartyName,
    string? CounterpartyContact,
    decimal NetReceivedUnits,
    decimal LotBookValue,
    IReadOnlyList<ExchangeAllocationDto> Allocations);
