using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// أحداث التفاعل (مشاهدة/اتصال/واتساب — docs/01 §3.4) + إحصاءات السوق.
/// التسجيل العام لسيارات منشورة؛ الإحصاءات على بيانات المستأجر (فلاتر العزل).
/// </summary>
public sealed class EventService(
    IAppDbContext db,
    IClock clock,
    ITenantContext tenant,
    ICarReadModel cars) : IEventService
{
    public async Task TrackAsync(string slug, TrackEventRequest request, string? ipAddress, string? userAgent, CancellationToken ct)
    {
        if (request.EventType is not (MarketplaceEventType.View or MarketplaceEventType.Contact or MarketplaceEventType.Whatsapp))
        {
            throw new AppValidationException("event type must be 0 (view), 1 (contact) or 2 (whatsapp)");
        }

        var car = await cars.GetStateBySlugAsync(slug, ct);
        if (car is null || car.ListingStatus != 1)
        {
            throw new NotFoundException("car not found");
        }

        db.Add(new Entities.MarketplaceEvents
        {
            TenantId = car.TenantId,
            CarId = car.Id,
            EventType = request.EventType,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CreatedAt = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    public Task<MarketplaceStatsDto> GetStatsAsync(CancellationToken ct)
    {
        var tenantId = tenant.RequireTenant();

        var events = db.Set<Entities.MarketplaceEvents>().Where(e => e.TenantId == tenantId).ToList();
        var shareIds = db.Set<Entities.PublicShares>().Where(s => s.TenantId == tenantId).Select(s => s.Id).ToList();
        var shareViews = db.SetUnfiltered<Entities.ShareViews>().Count(v => shareIds.Contains(v.ShareId));

        var reviews = db.Set<Entities.DealerReviews>()
            .Where(r => r.TenantId == tenantId && r.IsApproved)
            .ToList();
        var reports = db.Set<Entities.ListingReports>().Where(r => r.TenantId == tenantId).ToList();

        var stats = new MarketplaceStatsDto(
            events.Count(e => e.EventType == MarketplaceEventType.View),
            events.Count(e => e.EventType == MarketplaceEventType.Contact),
            events.Count(e => e.EventType == MarketplaceEventType.Whatsapp),
            shareViews,
            reviews.Count,
            reviews.Count == 0 ? 0m : decimal.Round(reviews.Average(r => (decimal)r.Rating), 2),
            reports.Count,
            reports.Count(r => r.Status is ReportStatus.New or ReportStatus.UnderInvestigation));
        return Task.FromResult(stats);
    }
}
