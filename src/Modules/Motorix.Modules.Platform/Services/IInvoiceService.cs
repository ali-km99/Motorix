using Motorix.Modules.Platform.Dtos;

namespace Motorix.Modules.Platform.Services;

/// <summary>فوترة الاشتراكات: فواتير بأرقام تسلسلية + دفعات + تفعيل تلقائي بعد السداد (docs/01 §3.6).</summary>
public interface IInvoiceService
{
    /// <summary>إنشاء فاتورة برقم تسلسلي لكل مستأجر (INV-000001...).</summary>
    Task<InvoiceDto> CreateAsync(CreateInvoiceRequest request, CancellationToken ct);

    Task<InvoiceDto?> GetAsync(long invoiceId, CancellationToken ct);

    /// <summary>قائمة الفواتير — بالمستأجر أو بالحالة (للإدارة)؛ للمستأجر الحالي عند غياب المرشحات.</summary>
    Task<IReadOnlyList<InvoiceDto>> ListAsync(long? tenantId, int? status, CancellationToken ct);

    /// <summary>إلغاء فاتورة غير مدفوعة (2).</summary>
    Task<InvoiceDto> CancelAsync(long invoiceId, CancellationToken ct);

    /// <summary>إرجاع فاتورة مدفوعة (3).</summary>
    Task<InvoiceDto> RefundAsync(long invoiceId, CancellationToken ct);

    /// <summary>تسجيل دفعة عبر البوابة — السداد الكامل يفعّل الاشتراك تلقائياً.</summary>
    Task<PaymentDto> RecordPaymentAsync(long invoiceId, RecordPaymentRequest request, CancellationToken ct);

    Task<IReadOnlyList<PaymentDto>> ListPaymentsAsync(long invoiceId, CancellationToken ct);
}
