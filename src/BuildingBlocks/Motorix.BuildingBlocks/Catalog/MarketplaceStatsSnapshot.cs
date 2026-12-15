namespace Motorix.BuildingBlocks.Catalog;

/// <summary>لقطة إحصاءات السوق للمنصة (أحداث/مشاركات/تقييمات/بلاغات/توثيق معلق).</summary>
public sealed record MarketplaceStatsSnapshot(
    long ShareLinks,
    long ShareViews,
    long EventsViews,
    long EventsContacts,
    long EventsWhatsapp,
    long ReviewsCount,
    decimal ReviewsAverage,
    long ReportsTotal,
    long ReportsOpen,
    long VerificationsPending);
