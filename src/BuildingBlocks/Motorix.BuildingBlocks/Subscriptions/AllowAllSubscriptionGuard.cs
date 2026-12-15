namespace Motorix.BuildingBlocks.Subscriptions;

/// <summary>
/// حارس لا يقيّد شيئاً — للاختبارات وكمُرحِّل افتراضي عندما لا تكون وحدة المنصة موصولة.
/// </summary>
public sealed class AllowAllSubscriptionGuard : ISubscriptionGuard
{
    public bool HasFeature(long tenantId, string featureCode) => true;

    public IReadOnlySet<long> TenantsWithFeature(IReadOnlyCollection<long> tenantIds, string featureCode) =>
        tenantIds.ToHashSet();

    public void EnsureFeature(long tenantId, string featureCode)
    {
    }

    public void EnsureWithinLimit(long tenantId, string featureCode, long usedCount)
    {
    }
}
