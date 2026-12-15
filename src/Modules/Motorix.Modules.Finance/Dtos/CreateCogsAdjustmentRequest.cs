namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// طلب تعديل تكلفة بعد البيع (OD-3 — SC-21/45): **ستة شروط إلزامية** — سبب + مرفق مؤيد
/// + صلاحية CogsAdjust + فترة مفتوحة + snapshot ثابت + Audit Trail؛ لا يمر بالمخزون.
/// </summary>
public sealed record CreateCogsAdjustmentRequest(
    long SaleDocumentId,
    string CorrectionReason,
    string AttachmentUrl,
    string? AttachmentDescription,
    long? SupplierId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    DateTime? DocDate,
    decimal? RecognitionRate,
    string? Notes);
