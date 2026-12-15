namespace Motorix.Modules.Finance.Dtos;

/// <summary>عرض مصروف تشغيلي.</summary>
public sealed record ExpenseDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long CategoryId,
    string CategoryName,
    string? Description,
    long? SupplierId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal? RecognitionRate,
    decimal FunctionalAmount,
    string? Notes,
    decimal OutstandingFunctional);
