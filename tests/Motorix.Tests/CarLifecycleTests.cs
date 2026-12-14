using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Tests;

/// <summary>دورة إعلان كاملة (المرحلة 3): مسودة → منشور → متوقف/مباع → مؤرشف + Slug + حذف ناعم.</summary>
public class CarLifecycleTests
{
    private static CreateCarRequest Sample(string brand = "Toyota", string model = "Corolla", int year = 2022) =>
        new(brand, model, year, 1, "white", null, 15000m, "LYD", null, 5, "auto", "petrol", null, 1.6m, "sedan", "good", 80000m, "km", "used", true, true, true, "cash");

    [Fact]
    public async Task FullListingLifecycle_DraftToArchived()
    {
        var fx = new DealerTestServices();
        var car = await fx.Cars.CreateAsync(Sample());

        Assert.Equal(0, car.ListingStatus);
        Assert.Equal("toyota-corolla-2022", car.Slug);
        Assert.Null(car.PublishedAt);

        var published = await fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(1));
        Assert.Equal(1, published.ListingStatus);
        Assert.NotNull(published.PublishedAt);

        var paused = await fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(2));
        Assert.Equal(2, paused.ListingStatus);
        Assert.Equal(published.PublishedAt, paused.PublishedAt);

        var resumed = await fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(1));
        Assert.Equal(1, resumed.ListingStatus);

        var sold = await fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(3));
        Assert.Equal(3, sold.ListingStatus);

        var archived = await fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(4));
        Assert.Equal(4, archived.ListingStatus);

        // مؤرشف = نهائية
        var ex = await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(1)));
        Assert.Equal(HttpStatus.BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task InvalidTransitions_Rejected()
    {
        var fx = new DealerTestServices();
        var car = await fx.Cars.CreateAsync(Sample());

        // مسودة → مباع مباشرة مرفوض
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(3)));

        // مسودة → مؤرشف مسموح (إتلاف)
        await fx.Cars.ChangeStatusAsync(car.Id, new StatusChangeRequest(4));
    }

    [Fact]
    public async Task Slug_UniquePerTenant_OnCollision()
    {
        var fx = new DealerTestServices();
        var first = await fx.Cars.CreateAsync(Sample());
        var second = await fx.Cars.CreateAsync(Sample());

        Assert.Equal("toyota-corolla-2022", first.Slug);
        Assert.Equal("toyota-corolla-2022-2", second.Slug);
    }

    [Fact]
    public async Task SoftDelete_HidesFromGetAndList()
    {
        var fx = new DealerTestServices();
        var car = await fx.Cars.CreateAsync(Sample());
        await fx.Cars.DeleteAsync(car.Id);

        await Assert.ThrowsAnyAsync<AppException>(() => fx.Cars.GetAsync(car.Id));
        var page = await fx.Cars.ListAsync(1, 20, null, null);
        Assert.Equal(0, page.TotalCount);
    }
}
