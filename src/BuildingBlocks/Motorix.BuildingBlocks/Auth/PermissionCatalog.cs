namespace Motorix.BuildingBlocks.Auth;

/// <summary>
/// مصفوفة الصلاحيات المعتمدة (11 ديسمبر 2026 — 23 أساسية + 7 مالية = 30).
/// المالك (Owner) و PlatformAdmin يتجاوزانها كلها تلقائياً.
/// </summary>
public static class PermissionCatalog
{
    // السيارات
    public const string CarsView = "CarsView";
    public const string CarsCreate = "CarsCreate";
    public const string CarsEdit = "CarsEdit";
    public const string CarsDelete = "CarsDelete";

    // العملاء
    public const string CustomersView = "CustomersView";
    public const string CustomersCreate = "CustomersCreate";
    public const string CustomersEdit = "CustomersEdit";
    public const string CustomersDelete = "CustomersDelete";

    // المبيعات (بلا تعديل مباشر — GAP-06: التصحيح بدورة المستندات)
    public const string SalesView = "SalesView";
    public const string SalesCreate = "SalesCreate";

    // الصيانة
    public const string MaintenanceView = "MaintenanceView";
    public const string MaintenanceCreate = "MaintenanceCreate";
    public const string MaintenanceEdit = "MaintenanceEdit";
    public const string MaintenanceDelete = "MaintenanceDelete";

    // المصروفات
    public const string ExpensesView = "ExpensesView";
    public const string ExpensesCreate = "ExpensesCreate";
    public const string ExpensesEdit = "ExpensesEdit";
    public const string ExpensesDelete = "ExpensesDelete";

    // المستخدمين
    public const string UsersView = "UsersView";
    public const string UsersManage = "UsersManage";

    // إعدادات المعرض
    public const string SettingsEdit = "SettingsEdit";

    // التقارير
    public const string ReportsView = "ReportsView";

    // المشاركة الخاصة
    public const string SharingManage = "SharingManage";

    // المالية (8 — 02 §3 + ملحق 9: PeriodClose صلاحية مستقلة)
    public const string TreasuryView = "TreasuryView";
    public const string TreasuryManage = "TreasuryManage";
    public const string ExchangeCreate = "ExchangeCreate";
    public const string PurchasesManage = "PurchasesManage";
    public const string CostsManage = "CostsManage";
    public const string AccountingView = "AccountingView";
    public const string CogsAdjust = "CogsAdjust";
    public const string PeriodClose = "PeriodClose";

    /// <summary>الكتالوج الكامل المعتمد (Code, Name, Category) — يُزرع في Permissions.</summary>
    public static readonly (string Code, string Name, string Category)[] All =
    {
        (CarsView, "عرض السيارات", "السيارات"),
        (CarsCreate, "إضافة سيارات", "السيارات"),
        (CarsEdit, "تعديل السيارات", "السيارات"),
        (CarsDelete, "حذف السيارات", "السيارات"),
        (CustomersView, "عرض العملاء", "العملاء"),
        (CustomersCreate, "إضافة عملاء", "العملاء"),
        (CustomersEdit, "تعديل العملاء", "العملاء"),
        (CustomersDelete, "حذف العملاء", "العملاء"),
        (SalesView, "عرض المبيعات", "المبيعات"),
        (SalesCreate, "إنشاء مبيعات", "المبيعات"),
        (MaintenanceView, "عرض الصيانة", "الصيانة"),
        (MaintenanceCreate, "إنشاء أوامر صيانة", "الصيانة"),
        (MaintenanceEdit, "تعديل أوامر الصيانة", "الصيانة"),
        (MaintenanceDelete, "حذف أوامر الصيانة", "الصيانة"),
        (ExpensesView, "عرض المصروفات", "المصروفات"),
        (ExpensesCreate, "إنشاء مصروفات", "المصروفات"),
        (ExpensesEdit, "تعديل المصروفات", "المصروفات"),
        (ExpensesDelete, "حذف المصروفات", "المصروفات"),
        (UsersView, "عرض المستخدمين", "المستخدمين"),
        (UsersManage, "إدارة المستخدمين", "المستخدمين"),
        (SettingsEdit, "تعديل إعدادات المعرض", "الإعدادات"),
        (ReportsView, "عرض التقارير", "التقارير"),
        (SharingManage, "إدارة المشاركة الخاصة", "المشاركة"),
        (TreasuryView, "عرض الخزائن", "الخزينة"),
        (TreasuryManage, "إدارة الخزائن", "الخزينة"),
        (ExchangeCreate, "إنشاء عمليات صرافة", "الصرافة"),
        (PurchasesManage, "إدارة المشتريات", "المشتريات"),
        (CostsManage, "إدارة التكاليف", "التكاليف"),
        (AccountingView, "عرض المحاسبة", "المحاسبة"),
        (CogsAdjust, "تعديل التكلفة بعد البيع (خاص — OD-3)", "المحاسبة"),
        (PeriodClose, "إقفال الفترات المحاسبية (قرار 1 — ملحق 9)", "المحاسبة"),
    };
}
