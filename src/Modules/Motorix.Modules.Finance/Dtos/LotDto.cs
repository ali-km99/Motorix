namespace Motorix.Modules.Finance.Dtos;

/// <summary>لوت وارد عملة (المصدر/التاريخ/السعر — OD-4).</summary>
public sealed record LotDto(
    long Id,
    long CashboxId,
    long SourceDocumentId,
    DateTime LotDate,
    decimal UnitsReceived,
    decimal EffectiveRate,
    decimal BookCostFunctional,
    bool SourceReversed,
    string? Notes);
