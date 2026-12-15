using System.Security.Claims;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Exceptions;
using Xunit;

namespace Motorix.Tests;

/// <summary>
/// المرحلة 16 — قاعدة PlatformAdmin بلا TenantId (docs/04 §3-4):
/// فلاتر المستأجر مفتوحة للوحة المنصة حتى لو حمل التوكن ادعاء tenantId من الدخول.
/// </summary>
public sealed class ClaimsTenantContextTests
{
    private static ClaimsPrincipal Principal(string role, string? tenantIdClaim)
    {
        var claims = new List<Claim> { new("role", role) };
        if (tenantIdClaim is not null)
        {
            claims.Add(new Claim("tenantId", tenantIdClaim));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Fact]
    public void TenantUser_Keeps_Tenant_Claim()
    {
        var context = new ClaimsTenantContext(Principal("Owner", "5"));
        Assert.Equal(5, context.TenantId);
        Assert.True(context.HasTenant);
        Assert.Equal(5, context.RequireTenant());
    }

    [Fact]
    public void PlatformAdmin_Has_No_Tenant_Even_With_Claim()
    {
        var context = new ClaimsTenantContext(Principal("PlatformAdmin", "5"));
        Assert.Null(context.TenantId);
        Assert.False(context.HasTenant);
        Assert.Throws<ForbiddenException>(() => context.RequireTenant());
    }

    [Fact]
    public void Anonymous_Has_No_Tenant()
    {
        var context = new ClaimsTenantContext(null);
        Assert.Null(context.TenantId);
    }
}
