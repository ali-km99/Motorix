namespace Motorix.Modules.Finance.Dtos;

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
