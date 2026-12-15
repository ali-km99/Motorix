namespace Motorix.Modules.Finance.Dtos;

/// <summary>عرض تعديل ما بعد البيع — قيد Dr COGS / Cr مورد أو نقد + مكوّن PostSale خارج LandedCost.</summary>
public sealed record CogsAdjustmentDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long SaleDocumentId,
    long CarId,
    string CorrectionReason,
    string AttachmentUrl,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal? RecognitionRate,
    decimal FunctionalAmount,
    long? SupplierId,
    long? CashboxId,
    string? Notes);
