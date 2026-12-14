using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Tests;

/// <summary>قرار 4 (ملحق 9): إدارة القائمة المرجعية للميزات للمالك فقط؛ الإسناد/الإزالة بـ CarsEdit.</summary>
public class FeaturePermissionsTests
{
    [Fact]
    public void Owner_Manages_FeatureList()
    {
        var owner = new FakeCurrentUser(1, "Owner");
        EndpointRoleExtensions.EnsureRole(owner, "Owner", "PlatformAdmin");
    }

    [Fact]
    public void StaffWithCarsEdit_Cannot_ManageFeatureList()
    {
        var staff = new FakeCurrentUser(12345, "Staff", new HashSet<string> { PermissionCatalog.CarsEdit, PermissionCatalog.CarsView });

        var ex = Assert.ThrowsAny<AppException>(() =>
            EndpointRoleExtensions.EnsureRole(staff, "Owner", "PlatformAdmin"));
        Assert.Equal(HttpStatus.Forbidden, ex.StatusCode);
    }

    [Fact]
    public async Task StaffWithCarsEdit_AssignsAndUnassigns()
    {
        var fx = new DealerTestServices();
        var car = await fx.Cars.CreateAsync(new CreateCarRequest(
            "Toyota", "Corolla", 2022, 1, "white", null, null, "LYD", null, null, null, null, null, null, null, null, null, null, null, true, true, true, null));
        var feature = await fx.Cars.CreateFeatureAsync(new CreateFeatureRequest("ABS", "safety"));

        await fx.Cars.AssignFeatureAsync(car.Id, feature.Id);
        await fx.Cars.UnassignFeatureAsync(car.Id, feature.Id);

        // الإسناد يتطلب CarsEdit — والموظف يملكها
        var staff = new FakeCurrentUser(12345, "Staff", new HashSet<string> { PermissionCatalog.CarsEdit });
        EndpointPermissionExtensions.EnsurePermission(staff, PermissionCatalog.CarsEdit);
    }

    [Fact]
    public async Task FeatureManagement_UpdateDelete_Work()
    {
        var fx = new DealerTestServices();
        var feature = await fx.Cars.CreateFeatureAsync(new CreateFeatureRequest("ABS", "safety"));

        var updated = await fx.Cars.UpdateFeatureAsync(feature.Id, new CreateFeatureRequest("ABS+", "safety"));
        Assert.Equal("ABS+", updated.Name);

        await fx.Cars.DeleteFeatureAsync(feature.Id);
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.UpdateFeatureAsync(feature.Id, new CreateFeatureRequest("X", "y")));
    }
}
