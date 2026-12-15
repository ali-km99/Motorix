using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Subscriptions;
using Motorix.Modules.Platform.Entities;

namespace Motorix.Modules.Platform.Services;

/// <summary>
/// حارس حدود الاشتراك الفعلي (docs/01 §3.6): قيم الخطة النشطة من `PlanFeatures`؛
/// -1 = غير محدود؛ **بلا اشتراك نشط = بلا حدود** (fail-open — المعارض الحقيقية تحصل على
/// «أساسية» عند Provision). القراءة متجاوزةً فلاتر المستأجر (الحارس يُستدعى بسياقات مختلفة).
/// </summary>
public sealed class SubscriptionGuard(IAppDbContext db) : ISubscriptionGuard
{
    public bool HasFeature(long tenantId, string featureCode) =>
        Resolve(tenantId, featureCode) is { BooleanValue: true };

    public IReadOnlySet<long> TenantsWithFeature(IReadOnlyCollection<long> tenantIds, string featureCode)
    {
        var result = new HashSet<long>();
        foreach (var tenantId in tenantIds)
        {
            if (HasFeature(tenantId, featureCode))
            {
                result.Add(tenantId);
            }
        }

        return result;
    }

    public void EnsureFeature(long tenantId, string featureCode)
    {
        if (!HasFeature(tenantId, featureCode))
        {
            throw new ForbiddenException("feature not available in current plan: " + featureCode);
        }
    }

    public void EnsureWithinLimit(long tenantId, string featureCode, long usedCount)
    {
        var value = Resolve(tenantId, featureCode);
        if (value is null || value.NumericValue < 0)
        {
            return; // بلا اشتراك أو غير محدود
        }

        if (usedCount >= value.NumericValue)
        {
            throw new ForbiddenException("plan limit exceeded: " + featureCode);
        }
    }

    /// <summary>قيمة الميزة في الخطة النشطة — null = بلا اشتراك/بلا ميزة (لا قيد).</summary>
    private PlanFeatures? Resolve(long tenantId, string featureCode)
    {
        var subscription = db.SetUnfiltered<TenantSubscriptions>()
            .Where(s => s.TenantId == tenantId && s.IsActive)
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefault();
        if (subscription is null)
        {
            return null;
        }

        return db.SetUnfiltered<PlanFeatures>()
            .Where(p => p.PlanId == subscription.PlanId)
            .AsEnumerable()
            .FirstOrDefault(p => FeatureCode(p.FeatureId) == featureCode);
    }

    private string? FeatureCode(long featureId) =>
        db.SetUnfiltered<SubscriptionFeatures>().FirstOrDefault(f => f.Id == featureId)?.Code;
}
