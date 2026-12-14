using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Tests;

/// <summary>قرار VIN المعتمد (قرار 3 — ملحق 9): 17 خانة A-Z0-9 بلا I/O/Q، فريد داخل المعرض وغير حساس لحالة الأحرف.</summary>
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
    public async Task Vin_Rejects_I_O_Q()
    {
        var fx = new DealerTestServices();
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A0043I2"))); // I
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A0043O2"))); // O
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A0043Q2"))); // Q
    }

    [Fact]
    public async Task Vin_Requires17_Alphanumeric_NoSymbols()
    {
        var fx = new DealerTestServices();
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A0043-2"))); // رمز
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A00435")));  // 16
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A004352X"))); // 18
    }

    [Fact]
    public async Task Vin_CaseInsensitiveUnique()
    {
        var fx = new DealerTestServices();
        await fx.Cars.CreateAsync(WithVin("1hgcm82633a004352"));
        var ex = await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.CreateAsync(WithVin("1HGCM82633A004352")));
        Assert.Equal(HttpStatus.Conflict, ex.StatusCode);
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
