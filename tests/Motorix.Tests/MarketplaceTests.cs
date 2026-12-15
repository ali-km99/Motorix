using System.Text.Json;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Dealer.Services;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Identity.Services;
using Motorix.Modules.Marketplace.Services;
using Xunit;

namespace Motorix.Tests;

/// <summary>
/// المرحلة 10 — السوق العام: بحث متقدم، صفحات عامة عبر slug، دليل معارض، سيارات مميزة.
/// التعقيم (لا تكلفة/ربح/VIN/ملاحظات) + إخفاء غير المنشور/غير النشط + تطبيع عربي + PageSize 1–50.
/// </summary>
public sealed class MarketplaceTests
{
    [Fact]
    public async Task Search_ArabicNormalization_Filters_Sort_And_Paging()
    {
        var (service, db) = NewMarketplace();
        var showroom = AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي");
        AddCar(db, showroom.Id, "car-a", "أوتو", "موديل", 2020, 100m, publishedAt: new DateTime(2026, 1, 1));
        AddCar(db, showroom.Id, "car-b", "أوتو", "موديل", 2021, 200m, publishedAt: new DateTime(2026, 2, 1));
        AddCar(db, showroom.Id, "car-c", "أوتو", "موديل", 2022, 300m, publishedAt: new DateTime(2026, 3, 1));

        // تطبيع عربي: "اوتو" بلا همزة تطابق "أوتو" + فلترة سعر + فرز سعر نازل
        var result = await service.SearchAsync(
            new CarFilterSpec
            {
                Q = "اوتو",
                PriceFrom = 150m,
            },
            "price_desc",
            1,
            2,
            CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal("car-c", result.Items[0].Slug);
        Assert.Equal("car-b", result.Items[1].Slug);

        // ترقيم: PageSize يُقيَّد بـ 50 كحد أقصى (B13)
        var clamped = await service.SearchAsync(new CarFilterSpec { Q = "اوتو" }, null, 1, 500, CancellationToken.None);
        Assert.Equal(50, clamped.PageSize);
        Assert.Equal(3, clamped.TotalCount);

        // فلترة سنة
        var byYear = await service.SearchAsync(
            new CarFilterSpec
            {
                YearFrom = 2021,
                YearTo = 2021,
            },
            null,
            1,
            10,
            CancellationToken.None);
        Assert.Equal("car-b", Assert.Single(byYear.Items).Slug);
    }

    [Fact]
    public async Task Search_Brand_Fuel_And_ShowroomCity_Filters()
    {
        var (service, db) = NewMarketplace();
        var tripoli = AddShowroom(db, 1, "show-t", "معرض ط", "تريبولي", verified: true);
        var benghazi = AddShowroom(db, 2, "show-b", "معرض ب", "بنغازي", verified: false);
        AddCar(db, tripoli.Id, "kia-1", "كيا", "سيراتو", 2021, 500m, fuel: "بنزين", transmission: "أوتوماتيك");
        AddCar(db, benghazi.Id, "kia-2", "كيا", "سبورتاج", 2022, 700m, fuel: "ديزل", transmission: "يدوي");

        var byBrand = await service.SearchAsync(new CarFilterSpec { Brand = "كيا" }, null, 1, 10, CancellationToken.None);
        Assert.Equal(2, byBrand.TotalCount);

        var byFuel = await service.SearchAsync(new CarFilterSpec { Fuel = "ديزل" }, null, 1, 10, CancellationToken.None);
        Assert.Equal("kia-2", Assert.Single(byFuel.Items).Slug);

        // فلترة المدينة تخص مَعرض السيارة لا السيارة نفسها — وتُطبَّق بالتطبيع العربي
        var byCity = await service.SearchAsync(new CarFilterSpec { City = "بنغازي" }, null, 1, 10, CancellationToken.None);
        Assert.Equal("kia-2", Assert.Single(byCity.Items).Slug);

        // فلتر سلاج المعرض — لصفحة «سيارات المعرض» (المرحلة 15)
        var byShowroom = await service.SearchAsync(new CarFilterSpec { Showroom = "show-b" }, null, 1, 10, CancellationToken.None);
        Assert.Equal("kia-2", Assert.Single(byShowroom.Items).Slug);
    }

    [Fact]
    public async Task CarDetails_Sanitized_IncrementsViews_HidesUnpublished()
    {
        var (service, db) = NewMarketplace();
        var showroom = AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: true);
        AddCar(
            db,
            showroom.Id,
            "secret-car",
            "كيا",
            "سيراتو",
            2021,
            900m,
            notes: "تكلفة 400 ألف وربح 20%",
            vin: "SECRETVIN123456789");

        var details = await service.GetCarAsync("secret-car", CancellationToken.None);
        Assert.NotNull(details);

        // التعقيم بالبناء: لا تكلفة/ربح/VIN/ملاحظات في أي استجابة سوق
        var json = JsonSerializer.Serialize(details);
        Assert.DoesNotContain("تكلفة", json);
        Assert.DoesNotContain("ربح", json);
        Assert.DoesNotContain("SECRETVIN", json);
        Assert.DoesNotContain("Notes", json);
        Assert.DoesNotContain("VinNumber", json);

        // عدّاد المشاهدات + بيانات المعرض مملوءة
        Assert.Equal(1L, details!.Car.ViewsCount);
        Assert.Equal("أوتو تريبولي", details.Car.ShowroomName);
        Assert.Equal("auto-tripoli", details.Car.ShowroomSlug);
        Assert.True(details.Car.ShowroomVerified);

        // غير المنشور = غير مرئي (404)
        AddCar(db, showroom.Id, "draft-car", "كيا", "ريو", 2020, 100m, listingStatus: 0);
        Assert.Null(await service.GetCarAsync("draft-car", CancellationToken.None));
    }

    [Fact]
    public async Task Search_Hides_InactiveShowroom_Deleted_And_Unpublished()
    {
        var (service, db) = NewMarketplace();
        var active = AddShowroom(db, 1, "show-a", "معرض نشط", "تريبولي", verified: true);
        var inactive = AddShowroom(db, 2, "show-x", "معرض موقوف", "تريبولي", verified: true, active: false);
        AddCar(db, active.Id, "visible", "كيا", "سيراتو", 2021, 500m);
        AddCar(db, active.Id, "deleted", "كيا", "ريو", 2021, 300m, deleted: true);
        AddCar(db, active.Id, "paused", "كيا", "سبورتاج", 2021, 400m, listingStatus: 2);
        AddCar(db, active.Id, "sold", "كيا", "بيجانتو", 2021, 200m, listingStatus: 3);
        AddCar(db, inactive.Id, "hidden", "كيا", "كارنفال", 2021, 800m);

        var result = await service.SearchAsync(new CarFilterSpec { Brand = "كيا" }, null, 1, 10, CancellationToken.None);
        Assert.Equal("visible", Assert.Single(result.Items).Slug);
    }

    [Fact]
    public async Task Featured_VerifiedShowrooms_First()
    {
        var (service, db) = NewMarketplace();
        var unverified = AddShowroom(db, 1, "show-u", "معرض بلا توثيق", "تريبولي", verified: false);
        var verified = AddShowroom(db, 2, "show-v", "معرض موثّق", "تريبولي", verified: true);
        AddCar(db, unverified.Id, "hot-unverified", "كيا", "سيراتو", 2021, 500m, views: 100);
        AddCar(db, verified.Id, "cold-verified", "هيونداي", "إلنترا", 2021, 450m, views: 1);

        var featured = await service.FeaturedAsync(10, CancellationToken.None);

        Assert.Equal(2, featured.Count);
        Assert.Equal("cold-verified", featured[0].Slug);
        Assert.True(featured[0].ShowroomVerified);
        Assert.Equal("hot-unverified", featured[1].Slug);

        // الحد الأقصى 50
        Assert.True((await service.FeaturedAsync(500, CancellationToken.None)).Count <= 50);
    }

    [Fact]
    public async Task ShowroomDirectory_City_And_Verified_Filters()
    {
        var (service, db) = NewMarketplace();
        AddShowroom(db, 1, "show-1", "معرض الفارس", "تريبولي", verified: true);
        AddShowroom(db, 2, "show-2", "معرض النصر", "تريبولي", verified: false);
        AddShowroom(db, 3, "show-3", "معرض البريق", "بنغازي", verified: true);

        var tripoli = await service.ListShowroomsAsync(
            new ShowroomFilterSpec
            {
                City = "تريبولي",
            },
            1,
            10,
            CancellationToken.None);
        Assert.Equal(2, tripoli.TotalCount);

        var verified = await service.ListShowroomsAsync(
            new ShowroomFilterSpec
            {
                Verified = true,
            },
            1,
            10,
            CancellationToken.None);
        Assert.Equal(2, verified.TotalCount);

        // بحث نصي بالتطبيع العربي على الاسم
        var byName = await service.ListShowroomsAsync(
            new ShowroomFilterSpec
            {
                Q = "الفارس",
            },
            1,
            10,
            CancellationToken.None);
        Assert.Equal("show-1", Assert.Single(byName.Items).Slug);
    }

    [Fact]
    public async Task ShowroomDetails_BySlug_HidesInactive()
    {
        var (service, db) = NewMarketplace();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: true);

        var details = await service.GetShowroomAsync("auto-tripoli", CancellationToken.None);
        Assert.NotNull(details);
        Assert.Equal("أوتو تريبولي", details!.Showroom.Name);
        Assert.True(details.Showroom.Verified);

        // معرض غير نشط غير مرئي في السوق
        AddShowroom(db, 2, "closed-shop", "معرض مغلق", "تريبولي", verified: true, active: false);
        Assert.Null(await service.GetShowroomAsync("closed-shop", CancellationToken.None));
    }

    [Fact]
    public async Task Search_VisibleAcrossTenants_EvenWhenCallerLoggedIn()
    {
        // المستخدم مسجّل الدخول لمستأجر آخر — السوق يتجاوز فلاتر المستأجر (docs/04 §3)
        var (service, db) = NewMarketplace(new FakeTenantContext(999));
        var one = AddShowroom(db, 1, "show-1", "معرض 1", "تريبولي", verified: true);
        var two = AddShowroom(db, 2, "show-2", "معرض 2", "بنغازي", verified: true);
        AddCar(db, one.Id, "car-1", "كيا", "سيراتو", 2021, 500m);
        AddCar(db, two.Id, "car-2", "هيونداي", "إلنترا", 2022, 600m);

        var result = await service.SearchAsync(new CarFilterSpec(), null, 1, 10, CancellationToken.None);
        Assert.Equal(2, result.TotalCount);
    }

    private static (PublicMarketplaceService Service, Motorix.Infrastructure.Persistence.MotorixDbContext Db) NewMarketplace(
        ITenantContext? caller = null)
    {
        var db = TestDb.Create(caller);
        var catalog = new PublicCarCatalog(db);
        var directory = new PublicShowroomDirectory(db);
        return (new PublicMarketplaceService(catalog, directory, new Motorix.BuildingBlocks.Subscriptions.AllowAllSubscriptionGuard()), db);
    }

    private static Tenants AddShowroom(
        Motorix.Infrastructure.Persistence.MotorixDbContext db,
        long id,
        string slug,
        string name,
        string city,
        bool verified = true,
        bool active = true)
    {
        var tenant = new Tenants
        {
            Id = id,
            Name = name,
            Slug = slug,
            FunctionalCurrencyCode = "LYD",
            IsActive = active,
            Status = active ? 1 : 2,
            VerificationStatus = verified ? 2 : 0,
            City = city,
            Phone = "0910000000",
            Email = slug + "@example.com",
        };
        db.Add(tenant);
        db.SaveChanges();
        return tenant;
    }

    private static Cars AddCar(
        Motorix.Infrastructure.Persistence.MotorixDbContext db,
        long tenantId,
        string slug,
        string brand,
        string model,
        int year,
        decimal? price,
        int listingStatus = 1,
        string? notes = null,
        string? vin = null,
        string? fuel = null,
        string? transmission = null,
        DateTime? publishedAt = null,
        int views = 0,
        bool deleted = false)
    {
        var car = new Cars
        {
            TenantId = tenantId,
            StatusId = 1,
            Brand = brand,
            Model = model,
            Year = year,
            ExteriorColor = "أبيض",
            SellingPrice = price,
            ListingCurrencyCode = "LYD",
            FuelType = fuel,
            Transmission = transmission,
            ListingStatus = listingStatus,
            Slug = slug,
            PublishedAt = publishedAt ?? DateTime.UtcNow,
            MarketplaceViewsCount = views,
            Notes = notes,
            VinNumber = vin,
            IsDeleted = deleted,
        };
        db.Add(car);
        db.SaveChanges();
        return car;
    }
}
