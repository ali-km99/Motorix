using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Tests;

/// <summary>VIN (تعريف B1 التفصيلي مفقود مع قواعد العمل — الفرضية الموثقة: 17 حرفاً ISO 3779 + فريد لكل معرض).</summary>
public class VinValidationTests
{
    private static CreateCarRequest WithVin(string? vin) =>
        new("Toyota", "Corolla", 2022, 1, "white", null, null, "LYD", vin, null, null, null, null, null, null, null, null, null, null, true, true, true, null);

    [Fact]
    public async Task DuplicateVin_SameTenant_Rejected()
    {
        var fx = new DealerTestServices();
        await fx.Cars.CreateAsync(WithVin("1HGCM82633A004352"));

        var ex = await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1hgcm82633a004352")));
        Assert.Equal(HttpStatus.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task SameVin_DifferentTenant_Allowed()
    {
        var fx1 = new DealerTestServices(tenantId: 1);
        var fx2 = new DealerTestServices(tenantId: 2);
        await fx1.Cars.CreateAsync(WithVin("1HGCM82633A004352"));
        var other = await fx2.Cars.CreateAsync(WithVin("1HGCM82633A004352"));

        Assert.NotEqual(0, other.Id);
    }

    [Fact]
    public async Task Vin_MustBe17_WhenProvided()
    {
        var fx = new DealerTestServices();
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("SHORT")));
        var car = await fx.Cars.CreateAsync(WithVin(null));
        Assert.Null(car.VinNumber);
    }

    [Fact]
    public async Task UpdatingSameCar_KeepsItsVin()
    {
        var fx = new DealerTestServices();
        var car = await fx.Cars.CreateAsync(WithVin("1HGCM82633A004352"));
        var updated = await fx.Cars.UpdateAsync(car.Id, new UpdateCarRequest(
            null, null, null, null, null, null, null, null, "1HGCM82633A004352", null, null, null, null, null, null, null, null, null, null, null, null, null, null));

        Assert.Equal("1HGCM82633A004352", updated.VinNumber);
    }
}
