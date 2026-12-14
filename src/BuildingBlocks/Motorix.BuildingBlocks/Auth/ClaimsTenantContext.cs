using System.Security.Claims;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.BuildingBlocks.Auth;

/// <summary>
/// سياق المستأجر من ادعاءات JWT فقط — المصدر الوحيد لـ TenantId (01 §3.1: لا يُقبل من العميل أبداً).
/// </summary>
public sealed class ClaimsTenantContext : ITenantContext
{
    private readonly ClaimsPrincipal? _principal;

    public ClaimsTenantContext(ClaimsPrincipal? principal)
    {
        _principal = principal;
    }

    public long? TenantId =>
        long.TryParse(_principal?.FindFirst("tenantId")?.Value, out var id) ? id : null;

    public bool HasTenant => TenantId.HasValue;

    public long RequireTenant() =>
        TenantId ?? throw new ForbiddenException("tenant context required");
}
