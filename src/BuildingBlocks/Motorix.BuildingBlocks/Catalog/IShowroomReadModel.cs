namespace Motorix.BuildingBlocks.Catalog;

/// <summary>
/// عقد قراءة المعارض للسوق العام — تُنفَّذ في وحدة الهوية (Tenants).
/// يعيد المعارض النشطة فقط (IsActive + Status=Active) — المعرض غير النشط غير مرئي في السوق.
/// </summary>
public interface IShowroomReadModel
{
    Task<IReadOnlyList<PublicShowroomItem>> ListActiveAsync(ShowroomFilterSpec filter, CancellationToken ct);

    /// <summary>معرض نشط بالمعرّف — للدمج مع نتائج السيارات (المفقود = غير نشط = يُستبعد).</summary>
    Task<IReadOnlyList<PublicShowroomItem>> GetByIdsAsync(IReadOnlyCollection<long> tenantIds, CancellationToken ct);

    Task<PublicShowroomDetails?> GetActiveBySlugAsync(string slug, CancellationToken ct);

    Task<PublicShowroomDetails?> GetActiveByIdAsync(long tenantId, CancellationToken ct);

    /// <summary>حالة التوثيق الحالية للمستأجر (Tenants.VerificationStatus) — null إذا لم يوجد.</summary>
    Task<int?> GetVerificationStatusAsync(long tenantId, CancellationToken ct);

    /// <summary>تحديث حالة التوثيق (تدفق التوثيق — مراجع المنصة) — يعيد false إذا لم يوجد المستأجر.</summary>
    Task<bool> SetVerificationStatusAsync(long tenantId, int verificationStatus, CancellationToken ct);

    /// <summary>تحديث متوسط التقييم وعدده (يُحسب من DealerReviews) — يعيد false إذا لم يوجد المستأجر.</summary>
    Task<bool> SetRatingsAsync(long tenantId, decimal averageRating, int reviewCount, CancellationToken ct);

    /// <summary>كل المعارض للإدارة (بلا فلترة نشاط) — إشراف المنصة (المرحلة 13).</summary>
    Task<IReadOnlyList<ShowroomAdminItem>> ListAllForAdminAsync(ShowroomFilterSpec filter, CancellationToken ct);

    /// <summary>تغيير حالة المعرض (Status 0-3 + IsActive) — إشراف المنصة؛ يعيد false إذا لم يوجد.</summary>
    Task<bool> SetTenantStatusAsync(long tenantId, int status, bool isActive, CancellationToken ct);
}
