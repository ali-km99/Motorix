namespace Motorix.Modules.Finance.Dtos;

/// <summary>طلب مركز صيانة — المورد اختياري (يُنشأ تلقائياً باسم المركز عند إغفاله) — 07 §7.</summary>
public sealed record CreateMaintenanceCenterRequest(
    string Name,
    string? Notes,
    long? SupplierId,
    IReadOnlyList<MaintenanceCenterPhoneSpec>? Phones);

/// <summary>هاتف مركز صيانة.</summary>
public sealed record MaintenanceCenterPhoneSpec(
    string? Label,
    string PhoneNumber);

/// <summary>عرض مركز صيانة (الوجه المالي = المورد ذو الالتزام).</summary>
public sealed record MaintenanceCenterDto(
    long Id,
    string Name,
    string? Notes,
    long SupplierId,
    IReadOnlyList<MaintenanceCenterPhoneSpec> Phones);

/// <summary>
/// طلب أمر صيانة (07 §7 — SC-19/20): سيارة + مركز + وصف العطل + المبلغ بعملته؛
/// Treatment = 0 Expense (افتراضي) أو 1 Capitalize (قبل البيع فقط — 400 بعد البيع).
/// </summary>
public sealed record CreateMaintenanceOrderRequest(
    long CarId,
    long CenterId,
    string IssueDescription,
    int Treatment,
    string CurrencyCode,
    decimal OriginalAmount,
    DateTime? DocDate,
    DateTime? DueDate,
    decimal? RecognitionRate,
    string? Notes);

/// <summary>
/// عرض أمر صيانة + حالته المشتقة من الإسندات (07 §7): غير مدفوع/جزئي/مدفوع.
/// </summary>
public sealed record MaintenanceOrderDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    long CarId,
    long CenterId,
    string IssueDescription,
    int Treatment,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal? RecognitionRate,
    decimal FunctionalAmount,
    decimal OutstandingFunctional,
    string PaymentState,
    string? Notes);
