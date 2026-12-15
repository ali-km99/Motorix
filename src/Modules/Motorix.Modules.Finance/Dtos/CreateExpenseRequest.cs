namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// طلب مصروف تشغيلي (docs/10 §2.5): تصنيف + مبلغ/عملة — آجل على مورد أو فوري من خزينة؛
/// غير مؤهل للرسملة ولا يدخل LandedCost إطلاقاً.
/// </summary>
public sealed record CreateExpenseRequest(
    long CategoryId,
    string? Description,
    long? SupplierId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    DateTime? DocDate,
    DateTime? DueDate,
    decimal? RecognitionRate,
    string? Notes);
