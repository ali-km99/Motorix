namespace Motorix.Modules.Platform.Dtos;

/// <summary>حالات فاتورة الاشتراك (schema): غير مدفوعة/مدفوعة/ملغاة/مُرتجعة.</summary>
public static class InvoiceStatus
{
    public const int Unpaid = 0;

    public const int Paid = 1;

    public const int Cancelled = 2;

    public const int Refunded = 3;
}
