namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>إحصاءات السوق للمستأجر (docs/01 — تحليلات).</summary>
public sealed record MarketplaceStatsDto(
    int Views,
    int Contacts,
    int WhatsappClicks,
    int ShareViews,
    int ReviewsCount,
    decimal AverageRating,
    int ReportsTotal,
    int ReportsOpen);
