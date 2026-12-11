using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Platform.Entities;
using Motorix.Modules.Treasury.Entities;

namespace Motorix.Infrastructure.Persistence.Seed;

/// <summary>
/// البيانات المزروعة عالمياً — المصدر: docs/02 §11 (Seeding).
/// ملاحظة: قوائم «كالسابق» (guide.md §5.2 — ملف مفقود) تُستكمل في المرحلة 1/3؛
/// القيم التالية مبدئية قابلة للتعديل وموسومة في التقرير.
/// </summary>
public static class GlobalSeedData
{
    public static readonly (string Code, string Name, byte MinorUnits)[] Currencies =
    {
        ("LYD", "الدينار الليبي", 3),
        ("USD", "الدولار الأمريكي", 2),
        ("EUR", "اليورو", 2),
        ("KRW", "الوون الكوري", 0),
        ("JPY", "الين الياباني", 0),
        ("SAR", "الريال السعودي", 2),
        ("AED", "الدرهم الإماراتي", 2),
        ("CNY", "اليوان الصيني", 2),
        ("TRY", "الليرة التركية", 2),
    };

    /// <summary>حالات السيارة 1..4 (02 §11) — أسماء إرشادية بانتظار guide.md المفقود.</summary>
    public static readonly (long Id, string Name)[] CarStatuses =
    {
        (1, "متاحة للبيع"),
        (2, "محجوزة"),
        (3, "مباعة"),
        (4, "تحت الصيانة"),
    };

    /// <summary>الصلاحيات الموثّقة في التصميم (02 §3 + 04 §7) — الـ23 الأساسية تُستكمل من guide.md.</summary>
    public static readonly (string Code, string Name, string Category)[] Permissions =
    {
        ("TreasuryView", "عرض الخزائن", "الخزينة"),
        ("TreasuryManage", "إدارة الخزائن", "الخزينة"),
        ("ExchangeCreate", "إنشاء عمليات صرافة", "الصرافة"),
        ("PurchasesManage", "إدارة المشتريات", "المشتريات"),
        ("CostsManage", "إدارة التكاليف", "التكاليف"),
        ("AccountingView", "عرض المحاسبة", "المحاسبة"),
        ("CogsAdjust", "تعديل التكلفة بعد البيع (خاص — OD-3)", "المحاسبة"),
        ("SalesView", "عرض المبيعات", "المبيعات"),
        ("SalesCreate", "إنشاء مبيعات", "المبيعات"),
    };

    /// <summary>الخطط الثلاث (01 §3.6).</summary>
    public static readonly (string Code, string Name)[] Plans =
    {
        ("basic", "أساسية"),
        ("professional", "احترافية"),
        ("business", "أعمال"),
    };

    /// <summary>ميزات الاشتراك (قالب مبدئي — شبكة الميزات «كما كانت» تحتاج guide.md).</summary>
    public static readonly (string Code, string Name, int Type)[] Features =
    {
        ("MaxCars", "حد عدد السيارات", 1),
        ("MaxStaffUsers", "حد عدد المستخدمين", 1),
        ("MaxImagesPerCar", "حد الصور لكل سيارة", 1),
        ("MarketplaceListing", "الظهور في السوق العام", 0),
        ("FeaturedListings", "إعلانات مميزة", 0),
        ("QrSharing", "رموز QR والمشاركة", 0),
    };

    /// <summary>شبكة الخطط: (كود الميزة → القيم basic, professional, business) — -1 غير محدود.</summary>
    public static readonly (string FeatureCode, int Basic, int Professional, int Business)[] PlanGrid =
    {
        ("MaxCars", 10, 50, -1),
        ("MaxStaffUsers", 2, 5, -1),
        ("MaxImagesPerCar", 5, 10, -1),
        ("MarketplaceListing", 1, 1, 1),
        ("FeaturedListings", 0, 1, 1),
        ("QrSharing", 1, 1, 1),
    };
}
