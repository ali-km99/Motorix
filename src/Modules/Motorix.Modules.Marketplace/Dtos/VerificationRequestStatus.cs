namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>حالات طلب التوثيق — متوافقة مع Tenants.VerificationStatus (1 معلّق/2 موثّق/3 مرفوض).</summary>
public static class VerificationRequestStatus
{
    public const int Pending = 1;

    public const int Approved = 2;

    public const int Rejected = 3;
}
