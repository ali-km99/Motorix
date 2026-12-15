using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>أحداث التفاعل (مشاهدة/اتصال/واتساب) + إحصاءات السوق للمستأجر.</summary>
public interface IEventService
{
    /// <summary>تسجيل حدث تفاعل لسيارة منشورة (زائر بلا توكن).</summary>
    Task TrackAsync(string slug, TrackEventRequest request, string? ipAddress, string? userAgent, CancellationToken ct);

    /// <summary>إحصاءات السوق للمستأجر الحالي (أحداث/مشاركات/تقييمات/بلاغات).</summary>
    Task<MarketplaceStatsDto> GetStatsAsync(CancellationToken ct);
}
