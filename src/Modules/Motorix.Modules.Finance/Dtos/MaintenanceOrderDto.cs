namespace Motorix.Modules.Finance.Dtos;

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
