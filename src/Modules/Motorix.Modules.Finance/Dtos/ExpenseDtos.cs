namespace Motorix.Modules.Finance.Dtos;

/// <summary>طلب تصنيف مصروف تشغيلي (docs/10 §2.5).</summary>
public sealed record CreateExpenseCategoryRequest(
    string Name);

/// <summary>عرض تصنيف مصروف.</summary>
public sealed record ExpenseCategoryDto(
    long CategoryId,
    string Name);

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
