namespace Motorix.Modules.Finance.Dtos;

/// <summary>عرض بيع مع snapshot التاريخي وحالته المشتقة (غير مدفوع/جزئي/مدفوع).</summary>
public sealed record SaleDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long CarId,
    long CustomerId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal? RecognitionRate,
    decimal FunctionalAmount,
    decimal CogsSnapshot,
    decimal GrossProfitSnapshot,
    decimal OutstandingFunctional,
    string PaymentState,
    string? Notes,
    IReadOnlyList<SaleInstallmentDto> Installments);
