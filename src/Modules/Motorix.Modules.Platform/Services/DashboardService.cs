using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Entities;

namespace Motorix.Modules.Platform.Services;

/// <summary>
/// لوحة المنصة (المرحلة 13): تركّب بيانات المعارض (Identity عبر العقد) + الاشتراكات/الفواتير
/// (بياناتها) + لقطة السوق (Marketplace عبر العقد) + عدد السيارات المنشورة (Dealer عبر العقد).
/// </summary>
public sealed class DashboardService(
    IAppDbContext db,
    IShowroomReadModel showrooms,
    ICarReadModel cars,
    IMarketplaceAdminStats market) : IDashboardService
{
    public async Task<PlatformDashboardDto> GetDashboardAsync(CancellationToken ct)
    {
        var all = await showrooms.ListAllForAdminAsync(new ShowroomFilterSpec(), ct);
        var snapshot = await market.GetSnapshotAsync(ct);
        var publishedCars = await cars.CountPublishedAsync(ct);

        var activeSubscriptions = db.Set<TenantSubscriptions>().Where(s => s.IsActive).ToList();
        var plans = db.Set<SubscriptionPlans>().ToList();
        var byPlan = activeSubscriptions
            .GroupBy(s => s.PlanId)
            .Select(g =>
            {
                var plan = plans.First(p => p.Id == g.Key);
                return new PlatformDashboardDto.PlanCount(plan.Code, plan.Name, g.Count());
            })
            .OrderBy(p => p.PlanCode)
            .ToList();

        var unpaid = db.Set<SubscriptionInvoices>().Where(i => i.Status == InvoiceStatus.Unpaid).ToList();

        return new PlatformDashboardDto(
            all.Count,
            all.Count(t => t.Status == 1),
            all.Count(t => t.Status == 2),
            all.Count(t => t.Status == 3),
            all.Count(t => t.VerificationStatus == 2),
            (int)snapshot.VerificationsPending,
            activeSubscriptions.Count,
            byPlan,
            db.Set<SubscriptionPayments>().Where(p => p.Status == PaymentStatus.Success).Sum(p => p.Amount),
            unpaid.Count,
            unpaid.Sum(i => i.Amount),
            (int)snapshot.ReportsTotal,
            (int)snapshot.ReportsOpen,
            publishedCars,
            snapshot);
    }

    public async Task<IReadOnlyList<ShowroomAdminItem>> ListShowroomsAsync(ShowroomFilterSpec filter, CancellationToken ct) =>
        await showrooms.ListAllForAdminAsync(filter, ct);

    public async Task<ShowroomAdminItem?> GetShowroomAsync(long tenantId, CancellationToken ct)
    {
        var all = await showrooms.ListAllForAdminAsync(new ShowroomFilterSpec(), ct);
        return all.FirstOrDefault(t => t.TenantId == tenantId);
    }

    public async Task<ShowroomAdminItem?> SetShowroomStatusAsync(long tenantId, int status, bool isActive, CancellationToken ct)
    {
        if (status is < 0 or > 3)
        {
            throw new AppValidationException("status must be between 0 and 3");
        }

        var done = await showrooms.SetTenantStatusAsync(tenantId, status, isActive, ct);
        return done ? await GetShowroomAsync(tenantId, ct) : null;
    }
}
