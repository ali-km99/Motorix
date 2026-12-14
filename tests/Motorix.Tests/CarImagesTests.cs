using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Tests;

/// <summary>B12: عمليات الصور (رئيسية/حذف) تحترم ملكية السيارة في المسار + المستأجر.</summary>
public class CarImagesTests
{
    private static CreateCarRequest Sample() =>
        new("Toyota", "Corolla", 2022, 1, "white", null, null, "LYD", null, null, null, null, null, null, null, null, null, null, null, true, true, true, null);

    [Fact]
    public async Task SetPrimary_AndDelete_RequireImageBelongsToCar()
    {
        var fx = new DealerTestServices();
        var carA = await fx.Cars.CreateAsync(Sample());
        var carB = await fx.Cars.CreateAsync(Sample());
        var imageOnA = await fx.Cars.AddImageAsync(carA.Id, new AddImageRequest("https://cdn/img-a1.jpg", null, null));

        // الصورة على A — عمليات B بها مرفوضة (B12)
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.SetPrimaryImageAsync(carB.Id, imageOnA.Id));
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.RemoveImageAsync(carB.Id, imageOnA.Id));

        // نفس السيارة → تعمل
        await fx.Cars.SetPrimaryImageAsync(carA.Id, imageOnA.Id);
        await fx.Cars.RemoveImageAsync(carA.Id, imageOnA.Id);
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.SetPrimaryImageAsync(carA.Id, imageOnA.Id));
    }

    [Fact]
    public async Task OnlyOnePrimaryImage_PerCar()
    {
        var fx = new DealerTestServices();
        var car = await fx.Cars.CreateAsync(Sample());
        var first = await fx.Cars.AddImageAsync(car.Id, new AddImageRequest("https://cdn/1.jpg", true, null));
        var second = await fx.Cars.AddImageAsync(car.Id, new AddImageRequest("https://cdn/2.jpg", true, null));

        var storedFirst = fx.Db.Set<Motorix.Modules.Dealer.Entities.CarImages>().Single(i => i.Id == first.Id);
        var storedSecond = fx.Db.Set<Motorix.Modules.Dealer.Entities.CarImages>().Single(i => i.Id == second.Id);
        Assert.False(storedFirst.IsPrimary);
        Assert.True(storedSecond.IsPrimary);
    }
}
