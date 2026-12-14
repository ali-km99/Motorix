using Motorix.BuildingBlocks.Abstractions;

namespace Motorix.Tests;

/// <summary>سياق مستأجر وهمي للاختبارات.</summary>
public sealed class FakeTenantContext : ITenantContext
{
    private readonly long? _tenantId;

    public FakeTenantContext(long? tenantId)
    {
        _tenantId = tenantId;
    }

    public long? TenantId => _tenantId;

    public bool HasTenant => _tenantId.HasValue;

    public long RequireTenant() =>
        _tenantId ?? throw new InvalidOperationException("tenant required");
}
