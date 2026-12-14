using System.Security.Claims;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.Tests;

/// <summary>قرار 1 (ملحق 9): إغلاق الفترة يتطلب PeriodClose حصراً — TreasuryManage لا يُغني عنها.</summary>
public class PeriodClosePermissionTests
{
    private static readonly IReadOnlySet<string> TreasuryOnly = new HashSet<string> { "TreasuryView", "TreasuryManage" };

    [Fact]
    public void PeriodClose_RequiresPeriodClosePermission()
    {
        var user = new FakeCurrentUser(12345, "Staff", new HashSet<string> { PermissionCatalog.PeriodClose });
        EndpointPermissionExtensions.EnsurePermission(user, PermissionCatalog.PeriodClose);
    }

    [Fact]
    public void TreasuryManage_DoesNotSubstitute_ForPeriodClose()
    {
        var user = new FakeCurrentUser(12345, "Staff", TreasuryOnly);

        var ex = Assert.ThrowsAny<AppException>(() =>
            EndpointPermissionExtensions.EnsurePermission(user, PermissionCatalog.PeriodClose));
        Assert.Equal(HttpStatus.Forbidden, ex.StatusCode);
    }

    [Fact]
    public void Owner_Bypasses_PeriodCloseGuard()
    {
        // المالك يتجاوز كل الصلاحيات داخل HasPermission (ClaimsCurrentUser — نفس التوكن الحقيقي)
        var owner = new ClaimsCurrentUser(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim("sub", "1"), new Claim("role", "Owner") }, "test-auth")));

        Assert.Equal("Owner", owner.Role);
        EndpointPermissionExtensions.EnsurePermission(owner, PermissionCatalog.PeriodClose);
        EndpointRoleExtensions.EnsureRole(owner, "Owner", "PlatformAdmin");
    }
}
