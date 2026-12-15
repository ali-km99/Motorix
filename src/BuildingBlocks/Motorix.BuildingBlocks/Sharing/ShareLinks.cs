namespace Motorix.BuildingBlocks.Sharing;

/// <summary>
/// المصدر الوحيد لمسارات السوق العامة (إصلاح B5 — «رابط المشاركة مفرد/جمع 404»):
/// كل رابط (مشاركة/سيارة/معرض) يُولَّد من هنا فقط، واختبار يمنع الانحراف.
/// </summary>
public static class ShareLinks
{
    /// <summary>المسار الموحّد لصفحة المشاركة.</summary>
    public static string Share(string token) => $"/share/{token}";

    /// <summary>المسار الموحّد لصفحة السيارة العامة.</summary>
    public static string Car(string slug) => $"/cars/{slug}";

    /// <summary>المسار الموحّد لصفحة المعرض العامة.</summary>
    public static string Showroom(string slug) => $"/showrooms/{slug}";

    /// <summary>رابط مطلق من أساس عام (للرموز QR).</summary>
    public static string Absolute(string baseUrl, string path) => baseUrl.TrimEnd('/') + path;
}
