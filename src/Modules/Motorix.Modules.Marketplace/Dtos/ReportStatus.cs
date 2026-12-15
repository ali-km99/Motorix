namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>حالات معالجة البلاغ (docs/01 §3.5): جديد/تحقيق/سحب الإعلان/رفض.</summary>
public static class ReportStatus
{
    public const int New = 0;

    public const int UnderInvestigation = 1;

    public const int ListingWithdrawn = 2;

    public const int Rejected = 3;
}
