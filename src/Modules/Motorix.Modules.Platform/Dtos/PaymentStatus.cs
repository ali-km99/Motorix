namespace Motorix.Modules.Platform.Dtos;

/// <summary>حالات دفعة الاشتراك (schema): معلقة/ناجحة/فاشلة.</summary>
public static class PaymentStatus
{
    public const int Pending = 0;

    public const int Success = 1;

    public const int Failed = 2;
}
