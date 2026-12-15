namespace Motorix.BuildingBlocks.Catalog;

/// <summary>
/// إحصاءات السوق العامة للمنصة (لوحة المؤشرات — المرحلة 13) — تُنفَّذ في وحدة السوق
/// (Marketplace) لأنها تملك جداول الأحداث/المشاركات/التقييمات/البلاغات/التوثيق.
/// </summary>
public interface IMarketplaceAdminStats
{
    Task<MarketplaceStatsSnapshot> GetSnapshotAsync(CancellationToken ct);
}
