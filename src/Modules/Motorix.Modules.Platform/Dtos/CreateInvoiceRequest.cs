namespace Motorix.Modules.Platform.Dtos;

/// <summary>إنشاء فاتورة اشتراك (المبلغ يُضبط يدوياً — الخطط بلا أسعار مخزنة).</summary>
public sealed record CreateInvoiceRequest(long TenantId, long PlanId, decimal Amount, string Currency, DateTime DueDate, string? Notes);
