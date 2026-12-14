using System.Security.Claims;
using Motorix.BuildingBlocks.Auth;

namespace Motorix.Tests;

/// <summary>سياقات JWT: sub/tenantId/role/permission — المالك يتجاوز كل الصلاحيات.</summary>
public class ClaimsContextTests
{
    private static ClaimsPrincipal Principal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Bearer"));

    [Fact]
    public void TenantContext_ReadsTenantIdClaim()
    {
        var context = new ClaimsTenantContext(Principal(new Claim("tenantId", "77")));
        Assert.Equal(77, context.TenantId);
        Assert.True(context.HasTenant);
    }

    [Fact]
    public void TenantContext_NoClaim_MeansNoTenant()
    {
        var context = new ClaimsTenantContext(Principal());
        Assert.Null(context.TenantId);
        Assert.False(context.HasTenant);
    }

    [Fact]
    public void CurrentUser_OwnerBypassesAllPermissions()
    {
        var user = new ClaimsCurrentUser(Principal(new Claim("sub", "1"), new Claim("role", "Owner")));
        Assert.True(user.HasPermission("TreasuryManage"));
        Assert.True(user.HasPermission("AnythingAtAll"));
    }

    [Fact]
    public void CurrentUser_Staff_NeedsExplicitPermission()
    {
        var user = new ClaimsCurrentUser(Principal(
            new Claim("sub", "1"),
            new Claim("role", "Staff"),
            new Claim("permission", "CarsView")));
        Assert.True(user.HasPermission("CarsView"));
        Assert.False(user.HasPermission("TreasuryManage"));
    }
}
