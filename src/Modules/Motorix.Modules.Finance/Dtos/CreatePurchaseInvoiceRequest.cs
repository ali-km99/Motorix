namespace Motorix.Modules.Finance.Dtos;

/// <summary>فاتورة شراء (مسودة) — سعر الاعتراف من FxRates أو موثق يدوياً (لا يُشتق من قيمة اللوت).</summary>
public sealed record CreatePurchaseInvoiceRequest(
    long SupplierId,
    string CurrencyCode,
    DateTime? DocDate,
    DateTime? DueDate,
    decimal? RecognitionRate,
    string? Notes,
    IReadOnlyList<PurchaseLineSpec> Lines);
