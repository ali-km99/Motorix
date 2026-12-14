namespace Motorix.Modules.Finance.Dtos;

/// <summary>عملية صرافة (خزينة→خزينة) — إنشاء+ترقيل ذرية (docs/10 §2.2).</summary>
public sealed record CreateExchangeDealRequest(
    long PaidCashboxId,
    long ReceivedCashboxId,
    decimal PaidAmount,
    decimal ReceivedAmount,
    decimal? ReferenceRate,
    CommissionSpec? Commission,
    IReadOnlyList<ExchangeAllocationSpec>? Allocations,
    string? CounterpartyName,
    string? CounterpartyContact,
    string? Notes,
    DateTime? OccurredAt);
