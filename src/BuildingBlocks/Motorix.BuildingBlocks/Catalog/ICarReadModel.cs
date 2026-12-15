namespace Motorix.BuildingBlocks.Catalog;

/// <summary>
/// عقد قراءة السيارات للسوق العام — تُنفَّذ في وحدة المعرض (Dealer).
/// docs/04: لا اعتماد بين الوحدات إلا عبر عقود في BuildingBlocks.
/// </summary>
public interface ICarReadModel
{
    /// <summary>
    /// سيارات منشورة فقط (ListingStatus=Published + غير محذوفة)، متجاوزةً فلاتر المستأجر
    /// (docs/04 §3) — المرشحات النصية تُطبَّق بعد التطبيع العربي.
    /// </summary>
    Task<IReadOnlyList<PublicCarItem>> ListPublishedAsync(CarFilterSpec filter, CancellationToken ct);

    /// <summary>تفاصيل سيارة منشورة عبر slug — الحقول العامة فقط (لا Notes/VIN/تكاليف).</summary>
    Task<PublicCarDetails?> GetPublishedBySlugAsync(string slug, CancellationToken ct);

    /// <summary>يزيد عدّاد مشاهدات السوق — يعيد false إذا لم تكن السيارة منشورة.</summary>
    Task<bool> TryIncrementViewsAsync(string slug, CancellationToken ct);

    /// <summary>حالة سيارة (أي حالة إدراج — للبلاغات/المشاركات) — null إذا غير موجودة أو محذوفة.</summary>
    Task<CarStateRef?> GetStateBySlugAsync(string slug, CancellationToken ct);

    /// <summary>حالة سيارة بالمعرّف (لإدارة المشاركات والتحقق من الملكية) — null إذا غير موجودة أو محذوفة.</summary>
    Task<CarStateRef?> GetStateByIdAsync(long carId, CancellationToken ct);

    /// <summary>تغيير حالة الإدراج (سحب إعلان بلاغ) — يعيد false إذا لم تكن السيارة موجودة.</summary>
    Task<bool> TrySetListingStatusAsync(long carId, int listingStatus, CancellationToken ct);

    /// <summary>عدد السيارات المنشورة (لوحة مؤشرات المنصة — المرحلة 13).</summary>
    Task<long> CountPublishedAsync(CancellationToken ct);
}
