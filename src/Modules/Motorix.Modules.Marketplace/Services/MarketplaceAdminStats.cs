using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// إحصاءات السوق للمنصة (المرحلة 13): أحداث/مشاركات/تقييمات/بلاغات/توثيق معلق —
/// بلا فلاتر مستأجر (تجميع عام لمؤشرات المنصة).
/// </summary>
public sealed class MarketplaceAdminStats(IAppDbContext db) : IMarketplaceAdminStats
{
    public Task<MarketplaceStatsSnapshot> GetSnapshotAsync(CancellationToken ct)
    {
        var events = db.SetUnfiltered<Entities.MarketplaceEvents>().ToList();
        var reviews = db.SetUnfiltered<Entities.DealerReviews>().Where(r => r.IsApproved).ToList();
        var reports = db.SetUnfiltered<Entities.ListingReports>().ToList();

        var snapshot = new MarketplaceStatsSnapshot(
            db.SetUnfiltered<Entities.PublicShares>().LongCount(),
            db.SetUnfiltered<Entities.ShareViews>().LongCount(),
            events.Count(e => e.EventType == MarketplaceEventType.View),
            events.Count(e => e.EventType == MarketplaceEventType.Contact),
            events.Count(e => e.EventType == MarketplaceEventType.Whatsapp),
            reviews.Count,
            reviews.Count == 0 ? 0m : decimal.Round(reviews.Average(r => (decimal)r.Rating), 2),
            reports.Count,
            reports.Count(r => r.Status is ReportStatus.New or ReportStatus.UnderInvestigation),
            db.SetUnfiltered<Entities.DealerVerifications>().LongCount(v => v.Status == VerificationRequestStatus.Pending));
        return Task.FromResult(snapshot);
    }
}
