using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Entities;

namespace Motorix.Modules.Platform.Services;

/// <summary>
/// اشتراكات المستأجرين: اشتراك نشط واحد لكل مستأجر — الإسناد ينهي السابق ويبدأ الجديد؛
/// سداد الفاتورة يفعّل خطة الفاتورة تلقائياً (docs/01 §3.6).
/// وجود المستأجر يُتحقق عبر عقد IShowroomReadModel (لا اعتماد بين الوحدات).
/// </summary>
public sealed class SubscriptionService(
    IAppDbContext db,
    IClock clock,
    ITenantContext tenant,
    IShowroomReadModel showrooms) : ISubscriptionService
{
    public async Task<SubscriptionDto> AssignAsync(long tenantId, long planId, CancellationToken ct)
    {
        var exists = await showrooms.GetVerificationStatusAsync(tenantId, ct);
        if (exists is null)
        {
            throw new NotFoundException("tenant not found");
        }

        return await ActivateCoreAsync(tenantId, planId, ct);
    }

    public async Task<SubscriptionDto> EndAsync(long subscriptionId, CancellationToken ct)
    {
        var subscription = db.Set<TenantSubscriptions>().FirstOrDefault(s => s.Id == subscriptionId)
            ?? throw new NotFoundException("subscription not found");
        if (!subscription.IsActive)
        {
            throw new ConflictException("subscription is already ended");
        }

        subscription.IsActive = false;
        subscription.EndedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Map(subscription);
    }

    public Task<SubscriptionDto?> GetForTenantAsync(long tenantId, CancellationToken ct)
    {
        var subscription = ActiveQuery(tenantId);
        return Task.FromResult(subscription is null ? null : Map(subscription));
    }

    public Task<SubscriptionDto?> GetMyAsync(CancellationToken ct)
    {
        var subscription = ActiveQuery(tenant.RequireTenant());
        return Task.FromResult(subscription is null ? null : Map(subscription));
    }

    public async Task<SubscriptionDto> ActivateForTenantAsync(long tenantId, long planId, CancellationToken ct)
    {
        var active = ActiveQuery(tenantId);
        if (active is not null && active.PlanId == planId)
        {
            return Map(active); // نفس الخطة — لا إعادة تفعيل
        }

        return await ActivateCoreAsync(tenantId, planId, ct);
    }

    private async Task<SubscriptionDto> ActivateCoreAsync(long tenantId, long planId, CancellationToken ct)
    {
        var plan = db.Set<SubscriptionPlans>().FirstOrDefault(p => p.Id == planId)
            ?? throw new NotFoundException("plan not found");
        if (!plan.IsActive)
        {
            throw new AppValidationException("plan is not active");
        }

        var current = ActiveQuery(tenantId);
        if (current is not null)
        {
            current.IsActive = false;
            current.EndedAt = clock.UtcNow;
        }

        var subscription = new TenantSubscriptions
        {
            TenantId = tenantId,
            PlanId = planId,
            IsActive = true,
            StartedAt = clock.UtcNow,
        };
        db.Add(subscription);
        await db.SaveChangesAsync(ct);
        return Map(subscription);
    }

    private TenantSubscriptions? ActiveQuery(long tenantId) =>
        db.Set<TenantSubscriptions>()
            .Where(s => s.TenantId == tenantId && s.IsActive)
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefault();

    private SubscriptionDto Map(TenantSubscriptions subscription)
    {
        var plan = db.Set<SubscriptionPlans>().First(p => p.Id == subscription.PlanId);
        return new SubscriptionDto(
            subscription.Id,
            subscription.TenantId,
            subscription.PlanId,
            plan.Code,
            plan.Name,
            subscription.IsActive,
            subscription.StartedAt,
            subscription.EndedAt);
    }
}
