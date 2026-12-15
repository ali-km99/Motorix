namespace Motorix.Modules.Platform.Dtos;

/// <summary>تسجيل دفعة على فاتورة (طريقة + مبلغ + مرجع اختياري).</summary>
public sealed record RecordPaymentRequest(int Method, decimal Amount, string? TransactionReference, string? Notes);
