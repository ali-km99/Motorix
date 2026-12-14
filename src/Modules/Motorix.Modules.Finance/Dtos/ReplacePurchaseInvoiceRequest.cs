namespace Motorix.Modules.Finance.Dtos;

/// <summary>بديل فاتورة شراء بسطور مصححة (07 §4.3) — العكس + البديل + إعادة الإسند في معاملة واحدة (BR-R3).</summary>
public sealed record ReplacePurchaseInvoiceRequest(
    string Reason,
    DateTime? DueDate,
    decimal? RecognitionRate,
    string? Notes,
    IReadOnlyList<PurchaseLineSpec> Lines);
