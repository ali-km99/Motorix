using Motorix.BuildingBlocks.Catalog;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Dealer.Services;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Identity.Services;
using Motorix.Modules.Marketplace.Services;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Services;
using Xunit;

namespace Motorix.Tests;

/// <summary>
/// المرحلة 13 — لوحة المنصة: إدارة المعارض وحالاتهم (نشط/موقوف/مرفوض) + مؤشرات
/// (معارض/اشتراكات/إيراد/طوابير) + إحصاءات السوق — إشراف PlatformAdmin.
/// </summary>
public sealed class PlatformDashboardTests
{
    [Fact]
    public async Task ShowroomManagement_ListFilter_And_SetStatus()
    {
        var fx = new DashboardFixture();
        AddShowroom(fx.StoreDb(), 1, "shop-a", "معرض الفارس", "تريبولي", status: 1, active: true, verified: 2);
        AddShowroom(fx.StoreDb(), 2, "shop-b", "معرض النصر", "بنغازي", status: 2, active: false, verified: 0);
        AddShowroom(fx.StoreDb(), 3, "shop-c", "معرض البريق", "تريبولي", status: 1, active: true, verified: 1);

        // قائمة + فلترة (مدينة/توثيق)
        var all = await fx.Dashboard.ListShowroomsAsync(new ShowroomFilterSpec(), CancellationToken.None);
        Assert.Equal(3, all.Count);
        var tripoli = await fx.Dashboard.ListShowroomsAsync(
            new ShowroomFilterSpec
            {
                City = "تريبولي",
            },
            CancellationToken.None);
        Assert.Equal(2, tripoli.Count);
        var verified = await fx.Dashboard.ListShowroomsAsync(
            new ShowroomFilterSpec
            {
                Verified = true,
            },
            CancellationToken.None);
        Assert.Equal("shop-a", Assert.Single(verified).Slug);

        // تغيير الحالة: نشط → موقوف (셩 يختفي من الدليل العام)
        var suspended = await fx.Dashboard.SetShowroomStatusAsync(1, 2, false, CancellationToken.None);
        Assert.Equal(2, suspended!.Status);
        Assert.False(suspended.IsActive);
        Assert.Equal("shop-b", (await fx.Dashboard.ListShowroomsAsync(new ShowroomFilterSpec { Verified = false }, CancellationToken.None)).OrderBy(t => t.TenantId).First().Slug);
        var publicDirectory = await fx.Showrooms.ListActiveAsync(new ShowroomFilterSpec(), CancellationToken.None);
        Assert.DoesNotContain(publicDirectory, s => s.Slug == "shop-a");

        // حالة غير معروفة = 400 + معرض مجهول = null
        await Assert.ThrowsAsync<Motorix.BuildingBlocks.Exceptions.AppValidationException>(() =>
            fx.Dashboard.SetShowroomStatusAsync(1, 9, true, CancellationToken.None));
        Assert.Null(await fx.Dashboard.SetShowroomStatusAsync(99, 1, true, CancellationToken.None));
    }

    [Fact]
    public async Task Dashboard_Kpis_ShowroomsBillingAndQueues()
    {
        var fx = new DashboardFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "shop-a", "معرض أ", "تريبولي", status: 1, active: true, verified: 2);
        AddShowroom(db, 2, "shop-b", "معرض ب", "بنغازي", status: 2, active: false, verified: 0);
        AddShowroom(db, 3, "shop-c", "معرض ج", "تريبولي", status: 3, active: false, verified: 3);

        // اشتراكات: اثنان نشطان (basic + professional) وواحد منتهٍ
        var basic = await fx.PlanIdAsync("basic");
        var professional = await fx.PlanIdAsync("professional");
        await fx.Subscriptions.ActivateForTenantAsync(1, basic, CancellationToken.None);
        await fx.Subscriptions.ActivateForTenantAsync(2, professional, CancellationToken.None);
        await fx.Subscriptions.ActivateForTenantAsync(3, basic, CancellationToken.None);
        var ended = await fx.Subscriptions.GetForTenantAsync(3, CancellationToken.None);
        await fx.Subscriptions.EndAsync(ended!.Id, CancellationToken.None);

        // فواتير: واحدة مدفوعة (إيراد 800) وأخرى غير مدفوعة (500)
        _ = await fx.Invoices.CreateAsync(new CreateInvoiceRequest(1, basic, 800m, "LYD", DateTime.UtcNow.AddDays(7), null), CancellationToken.None);
        var paid = await fx.Invoices.ListAsync(1, null, CancellationToken.None);
        _ = await fx.Invoices.RecordPaymentAsync(paid[0].Id, new RecordPaymentRequest(PaymentMethod.Cash, 800m, null, null), CancellationToken.None);
        _ = await fx.Invoices.CreateAsync(new CreateInvoiceRequest(2, professional, 500m, "LYD", DateTime.UtcNow.AddDays(7), null), CancellationToken.None);

        // طلب توثيق معلق + بلاغ مفتوح
        _ = await db.Set<Motorix.Modules.Marketplace.Entities.DealerVerifications>().AddAsync(new Motorix.Modules.Marketplace.Entities.DealerVerifications
        {
            TenantId = 1,
            Status = 1,
            SubmittedAt = DateTime.UtcNow,
        });
        _ = await db.Set<Motorix.Modules.Marketplace.Entities.ListingReports>().AddAsync(new Motorix.Modules.Marketplace.Entities.ListingReports
        {
            CarId = 1,
            TenantId = 1,
            Reason = 0,
            Status = 0,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var dash = await fx.Dashboard.GetDashboardAsync(CancellationToken.None);
        Assert.Equal(3, dash.ShowroomsTotal);
        Assert.Equal(1, dash.ShowroomsActive);
        Assert.Equal(1, dash.ShowroomsSuspended);
        Assert.Equal(1, dash.ShowroomsClosed);
        Assert.Equal(1, dash.ShowroomsVerified);
        Assert.Equal(1, dash.VerificationsPending);
        Assert.Equal(2, dash.ActiveSubscriptions);
        Assert.Equal(2, dash.SubscriptionsByPlan.Count);
        Assert.Equal(800m, dash.RevenueTotal);
        Assert.Equal(1, dash.InvoicesUnpaidCount);
        Assert.Equal(500m, dash.InvoicesUnpaidAmount);
        Assert.Equal(1, dash.ReportsTotal);
        Assert.Equal(1, dash.ReportsOpen);
    }

    [Fact]
    public async Task Dashboard_MarketSnapshot_And_PublishedCars()
    {
        var fx = new DashboardFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "shop-a", "معرض أ", "تريبولي", status: 1, active: true, verified: 2);
        AddPublishedCar(db, 1, "car-1");
        AddPublishedCar(db, 1, "car-2");

        // أحداث + مشاركة + مشاهدة + تقييم
        db.Add(new Motorix.Modules.Marketplace.Entities.MarketplaceEvents { TenantId = 1, CarId = 1, EventType = 0, CreatedAt = DateTime.UtcNow });
        db.Add(new Motorix.Modules.Marketplace.Entities.MarketplaceEvents { TenantId = 1, CarId = 1, EventType = 1, CreatedAt = DateTime.UtcNow });
        var share = new Motorix.Modules.Marketplace.Entities.PublicShares
        {
            TenantId = 1,
            CarId = 1,
            Token = "tok",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        db.Add(share);
        await db.SaveChangesAsync();
        db.Add(new Motorix.Modules.Marketplace.Entities.ShareViews { ShareId = share.Id, ViewedAt = DateTime.UtcNow });
        db.Add(new Motorix.Modules.Marketplace.Entities.DealerReviews
        {
            TenantId = 1,
            MarketplaceUserId = 5,
            Rating = 4,
            IsApproved = true,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var dash = await fx.Dashboard.GetDashboardAsync(CancellationToken.None);
        Assert.Equal(2, dash.PublishedCars);
        Assert.Equal(1, dash.Market.ShareLinks);
        Assert.Equal(1, dash.Market.ShareViews);
        Assert.Equal(1, dash.Market.EventsViews);
        Assert.Equal(1, dash.Market.EventsContacts);
        Assert.Equal(0, dash.Market.EventsWhatsapp);
        Assert.Equal(1, dash.Market.ReviewsCount);
        Assert.Equal(4m, dash.Market.ReviewsAverage);
    }

    private static void AddShowroom(
        MotorixDbContext db,
        long id,
        string slug,
        string name,
        string city,
        int status,
        bool active,
        int verified)
    {
        db.Add(new Tenants
        {
            Id = id,
            Name = name,
            Slug = slug,
            FunctionalCurrencyCode = "LYD",
            IsActive = active,
            Status = status,
            VerificationStatus = verified,
            City = city,
        });
        db.SaveChanges();
    }

    private static void AddPublishedCar(MotorixDbContext db, long tenantId, string slug)
    {
        db.Add(new Motorix.Modules.Dealer.Entities.Cars
        {
            TenantId = tenantId,
            StatusId = 1,
            Brand = "كيا",
            Model = "X",
            Year = 2024,
            ExteriorColor = "أبيض",
            ListingCurrencyCode = "LYD",
            ListingStatus = 1,
            Slug = slug,
            PublishedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    /// <summary>متجر مشترك + خدمات حقيقية (حارس حدود كامل كما في الإنتاج).</summary>
    private sealed class DashboardFixture
    {
        private readonly string _store = $"motorix-dashboard-{Guid.NewGuid():N}";

        public DashboardFixture()
        {
            var db = TestDb.CreateShared(_store, null);
            foreach (var (id, name) in GlobalSeedData.CarStatuses)
            {
                db.Add(new Motorix.Modules.Dealer.Entities.CarStatuses
                {
                    Id = id,
                    Name = name,
                });
            }

            foreach (var (code, name) in GlobalSeedData.Plans)
            {
                db.Add(new Motorix.Modules.Platform.Entities.SubscriptionPlans
                {
                    Code = code,
                    Name = name,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                });
            }

            db.SaveChanges();
            SwitchTo(null, 1, "PlatformAdmin");
        }

        public MotorixDbContext Db { get; private set; } = null!;

        public PublicShowroomDirectory Showrooms { get; private set; } = null!;

        public SubscriptionService Subscriptions { get; private set; } = null!;

        public InvoiceService Invoices { get; private set; } = null!;

        public DashboardService Dashboard { get; private set; } = null!;

        public MotorixDbContext StoreDb() => TestDb.CreateShared(_store, null);

        public void SwitchTo(long? tenantId, long userId, string? role)
        {
            var tenantContext = new FakeTenantContext(tenantId);
            Db = TestDb.CreateShared(_store, tenantContext);
            var clock = new SystemClock();
            Showrooms = new PublicShowroomDirectory(Db);
            Subscriptions = new SubscriptionService(Db, clock, tenantContext, Showrooms);
            Invoices = new InvoiceService(Db, clock, new FakeCurrentUser(userId, role), [new ManualPaymentGatewayProvider()], Subscriptions);
            Dashboard = new DashboardService(Db, Showrooms, new PublicCarCatalog(Db), new MarketplaceAdminStats(Db));
        }

        public async Task<long> PlanIdAsync(string code) =>
            (await new PlanService(Db, new SystemClock()).ListPlansAsync(CancellationToken.None)).First(p => p.Code == code).Id;
    }
}
