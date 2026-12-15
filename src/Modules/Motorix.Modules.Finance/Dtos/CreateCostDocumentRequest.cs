namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// مستند تكلفة مشتركة (07 §5.1): نوع + معالجة رأسمالي/تشغيلي + التزام مورد أو خروج نقدي فوري.
/// التوزيعات اختيارية عند الإنشاء — تُضبط عبر PUT قبل الترحيل.
/// </summary>
public sealed record CreateCostDocumentRequest(
    int CostType,
    int Treatment,
    long? SupplierId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    DateTime? DocDate,
    DateTime? DueDate,
    decimal? RecognitionRate,
    string? Notes);
