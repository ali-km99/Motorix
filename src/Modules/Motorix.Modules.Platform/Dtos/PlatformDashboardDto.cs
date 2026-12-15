using Motorix.BuildingBlocks.Catalog;

namespace Motorix.Modules.Platform.Dtos;

/// <summary>لوحة مؤشرات المنصة (المرحلة 13): معارض/اشتراكات/إيراد/طوابير + لقطة السوق.</summary>
public sealed record PlatformDashboardDto(
    int ShowroomsTotal,
    int ShowroomsActive,
    int ShowroomsSuspended,
    int ShowroomsClosed,
    int ShowroomsVerified,
    int VerificationsPending,
    int ActiveSubscriptions,
    IReadOnlyList<PlanCount> SubscriptionsByPlan,
    decimal RevenueTotal,
    int InvoicesUnpaidCount,
    decimal InvoicesUnpaidAmount,
    int ReportsTotal,
    int ReportsOpen,
    long PublishedCars,
    MarketplaceStatsSnapshot Market)
{
    /// <summary>عدد الاشتراكات النشطة لكل خطة.</summary>
    public sealed record PlanCount(string PlanCode, string PlanName, int Count);
}
