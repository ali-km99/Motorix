namespace Motorix.Modules.Finance.Dtos;

public sealed record PurchaseInvoiceDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    DateTime? DueDate,
    int Status,
    long SupplierId,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal RecognitionRate,
    decimal FunctionalAmount,
    string? Notes,
    decimal PaidFunctional,
    decimal OutstandingFunctional,
    IReadOnlyList<PurchaseLineDto> Lines);
