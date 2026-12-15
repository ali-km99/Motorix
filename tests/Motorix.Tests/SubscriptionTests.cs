using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Dealer.Cars;
using Motorix.Modules.Dealer.Dtos;
using Motorix.Modules.Dealer.Services;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Dtos;
using Motorix.Modules.Identity.Management;
using Motorix.Modules.Identity.Services;
using Motorix.Modules.Marketplace.Services;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Services;
using Xunit;

namespace Motorix.Tests;

/// <summary>
/// المرحلة 12 — الاشتراكات والفوترة: خطط/ميزات ديناميكية (-1 غير محدود)، فرض الحدود (403)،
/// فواتير بأرقام تسلسلية + دفعات بسبع طرق + تفعيل تلقائي بعد السداد + IPaymentGatewayProvider.
/// </summary>
public sealed class SubscriptionTests
{
    [Fact]
    public async Task PlanGrid_Seeded_AndResetByAdmin()
    {
        var fx = new BillingFixture();

        // الخطط الثلاث مزروعة (basic/professional/business) + شبكة basic: MaxCars=10
        var plans = await fx.Plans.ListPlansAsync(CancellationToken.None);
        Assert.Equal(3, plans.Count);
        var basic = plans.First(p => p.Code == "basic");
        var grid = await fx.Plans.GetPlanFeaturesAsync(basic.Id, CancellationToken.None);
        Assert.Equal(6, grid.Count);
        Assert.Equal(10, grid.First(v => v.FeatureCode == "MaxCars").NumericValue);

        // ضبط الشبكة يحل محل السابقة + رفض كود مجهول/قيمة سالبة
        var updated = await fx.Plans.SetPlanFeaturesAsync(
            basic.Id,
            new SetPlanFeaturesRequest([new PlanFeatureValueDto("MaxCars", 1, false, 3)]),
            CancellationToken.None);
        Assert.Single(updated);
        Assert.Equal(3, updated[0].NumericValue);
        await Assert.ThrowsAsync<AppValidationException>(() =>
            fx.Plans.SetPlanFeaturesAsync(
                basic.Id,
                new SetPlanFeaturesRequest([new PlanFeatureValueDto("Nope", 1, false, 3)]),
                CancellationToken.None));

        // أكواد فريدة
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Plans.CreatePlanAsync(new CreatePlanRequest("basic", "مكرر"), CancellationToken.None));
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Plans.CreateFeatureAsync(new Motorix.Modules.Platform.Dtos.CreateFeatureRequest("MaxCars", "مكرر", 1), CancellationToken.None));
    }

    [Fact]
    public async Task Enforcement_MaxCars_BasicLimit_ThenUnlimited()
    {
        var fx = new BillingFixture();
        fx.SwitchTo(1);
        await fx.ActivateAsync(1, "basic"); // MaxCars=10

        for (var i = 0; i < 10; i++)
        {
            _ = await fx.Cars.CreateAsync(Sample());
        }

        // التجاوز = 403 (docs/01 §3.6)
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Cars.CreateAsync(Sample()));

        // أعمال (-1 غير محدود) → لا حد
        await fx.ActivateAsync(1, "business");
        _ = await fx.Cars.CreateAsync(Sample());
    }

    [Fact]
    public async Task Enforcement_MaxStaffUsers_And_MaxImagesPerCar()
    {
        var fx = new BillingFixture();
        fx.SwitchTo(1, 12345);
        await fx.ActivateAsync(1, "basic"); // MaxStaffUsers=2 ، MaxImagesPerCar=5

        _ = await fx.Users.CreateAsync(new CreateUserRequest("staff1", "s1@example.com", "Str0ngPass!", []));
        _ = await fx.Users.CreateAsync(new CreateUserRequest("staff2", "s2@example.com", "Str0ngPass!", []));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Users.CreateAsync(new CreateUserRequest("staff3", "s3@example.com", "Str0ngPass!", [])));

        var car = await fx.Cars.CreateAsync(Sample());
        for (var i = 0; i < 5; i++)
        {
            _ = await fx.Cars.AddImageAsync(car.Id, new AddImageRequest($"https://img/{i}.jpg", null, null));
        }

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Cars.AddImageAsync(car.Id, new AddImageRequest("https://img/6.jpg", null, null)));
    }

    [Fact]
    public async Task Enforcement_FeatureGates_QrSharing_And_FeaturedListings()
    {
        var fx = new BillingFixture();
        var db = fx.StoreDb();

        // معرضان: أساسية (FeaturedListings=0) واحترافية (1)
        AddShowroom(db, 1, "basic-shop", "معرض أساسي", "تريبولي");
        AddShowroom(db, 2, "pro-shop", "معرض احترافي", "بنغازي");
        AddCar(db, 1, "basic-car", "كيا");
        AddCar(db, 2, "pro-car", "هيونداي");

        // QrSharing=0 في الأساسية → 403
        fx.SwitchTo(1);
        await fx.ActivateAsync(1, "basic");
        await fx.DisableFeatureAsync("basic", "QrSharing");
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Shares.CreateAsync(0, null, null, CancellationToken.None));

        // الإعلانات المميزة: الأساسية مستثناة، الاحترافية ظاهرة
        fx.SwitchTo(2);
        await fx.ActivateAsync(2, "professional");
        fx.SwitchTo(null);
        var featured = await fx.Marketplace.FeaturedAsync(10, CancellationToken.None);
        Assert.Equal("pro-car", Assert.Single(featured).Slug);
    }

    [Fact]
    public async Task Invoice_SerialNumbers_AndStatusFlow()
    {
        var fx = new BillingFixture();
        fx.SwitchTo(null, 1, "PlatformAdmin");
        var basic = await fx.PlanIdAsync("basic");

        // أرقام تسلسلية لكل مستأجر
        var first = await fx.Invoices.CreateAsync(
            new CreateInvoiceRequest(1, basic, 500m, "LYD", DateTime.UtcNow.AddDays(7), null),
            CancellationToken.None);
        var second = await fx.Invoices.CreateAsync(
            new CreateInvoiceRequest(1, basic, 700m, "LYD", DateTime.UtcNow.AddDays(14), null),
            CancellationToken.None);
        Assert.Equal("INV-000001", first.InvoiceNumber);
        Assert.Equal("INV-000002", second.InvoiceNumber);

        // دورة الحالة: غير مدفوعة → ملغاة (2)؛ المدفوعة تُرجَع (3) ولا تُلغى
        var cancelled = await fx.Invoices.CancelAsync(first.Id, CancellationToken.None);
        Assert.Equal(InvoiceStatus.Cancelled, cancelled.Status);
        await Assert.ThrowsAsync<ConflictException>(() => fx.Invoices.CancelAsync(first.Id, CancellationToken.None));

        _ = await fx.Invoices.RecordPaymentAsync(
            second.Id,
            new RecordPaymentRequest(PaymentMethod.Cash, 700m, null, null),
            CancellationToken.None);
        var refunded = await fx.Invoices.RefundAsync(second.Id, CancellationToken.None);
        Assert.Equal(InvoiceStatus.Refunded, refunded.Status);
        await Assert.ThrowsAsync<ConflictException>(() => fx.Invoices.CancelAsync(second.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Payment_PartialThenFull_AutoActivatesSubscription()
    {
        var fx = new BillingFixture();
        fx.SwitchTo(null, 1, "PlatformAdmin");
        var professional = await fx.PlanIdAsync("professional");

        var invoice = await fx.Invoices.CreateAsync(
            new CreateInvoiceRequest(1, professional, 1000m, "LYD", DateTime.UtcNow.AddDays(7), null),
            CancellationToken.None);

        // دفعة جزئية → الفاتورة غير مدفوعة والاشتراك لا يُفعَّل
        _ = await fx.Invoices.RecordPaymentAsync(
            invoice.Id,
            new RecordPaymentRequest(PaymentMethod.BankTransfer, 400m, "TR-1", null),
            CancellationToken.None);
        Assert.Equal(InvoiceStatus.Unpaid, (await fx.Invoices.GetAsync(invoice.Id, CancellationToken.None))!.Status);
        Assert.Null(await fx.Subscriptions.GetForTenantAsync(1, CancellationToken.None));

        // التحصيل الكامل → مدفوعة + **تفعيل الاشتراك تلقائياً** (docs/01 §3.6)
        _ = await fx.Invoices.RecordPaymentAsync(
            invoice.Id,
            new RecordPaymentRequest(PaymentMethod.Sadad, 600m, null, null),
            CancellationToken.None);
        var paid = await fx.Invoices.GetAsync(invoice.Id, CancellationToken.None);
        Assert.Equal(InvoiceStatus.Paid, paid!.Status);
        Assert.NotNull(paid.PaidAt);
        var subscription = await fx.Subscriptions.GetForTenantAsync(1, CancellationToken.None);
        Assert.Equal("professional", subscription!.PlanCode);

        // تجاوز مبلغ الفاتورة = 400
        var small = await fx.Invoices.CreateAsync(
            new CreateInvoiceRequest(1, professional, 500m, "LYD", DateTime.UtcNow.AddDays(7), null),
            CancellationToken.None);
        await Assert.ThrowsAsync<AppValidationException>(() =>
            fx.Invoices.RecordPaymentAsync(
                small.Id,
                new RecordPaymentRequest(PaymentMethod.Cash, 600m, null, null),
                CancellationToken.None));
    }

    [Fact]
    public async Task NoSubscription_FailOpen_ProvisionAssignsBasic()
    {
        var fx = new BillingFixture();
        var db = fx.StoreDb();

        // بلا اشتراك = بلا حدود (fail-open موثّق)
        fx.SwitchTo(2);
        for (var i = 0; i < 12; i++)
        {
            _ = await fx.Cars.CreateAsync(Sample());
        }

        // Provision يمنح «أساسية» افتراضياً — والحدود تُفرض بعدها
        AddShowroom(db, 3, "new-shop", "معرض جديد", "تريبولي");
        await new TenantProvisionerService(db).ProvisionAsync(3, CancellationToken.None);

        fx.SwitchTo(null, 1, "PlatformAdmin");
        var subscription = await fx.Subscriptions.GetForTenantAsync(3, CancellationToken.None);
        Assert.Equal("basic", subscription!.PlanCode);

        fx.SwitchTo(3);
        for (var i = 0; i < 10; i++)
        {
            _ = await fx.Cars.CreateAsync(Sample());
        }

        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Cars.CreateAsync(Sample()));
    }

    private static CreateCarRequest Sample() =>
        new("Toyota", "Corolla", 2022, 1, "white", null, null, "LYD", null, null, null, null, null, null, null, null, null, null, null, true, true, true, null);

    private static void AddShowroom(MotorixDbContext db, long id, string slug, string name, string city)
    {
        db.Add(new Motorix.Modules.Identity.Entities.Tenants
        {
            Id = id,
            Name = name,
            Slug = slug,
            FunctionalCurrencyCode = "LYD",
            IsActive = true,
            Status = 1,
            VerificationStatus = 0,
            City = city,
        });
        db.SaveChanges();
    }

    private static void AddCar(MotorixDbContext db, long tenantId, string slug, string brand)
    {
        db.Add(new Motorix.Modules.Dealer.Entities.Cars
        {
            TenantId = tenantId,
            StatusId = 1,
            Brand = brand,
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

    /// <summary>
    /// متجر مشترك + سياقات قابلة للتبديل + حارس حدود حقيقي (GlobalSeedData كما في DatabaseSeeder).
    /// </summary>
    private sealed class BillingFixture
    {
        private readonly string _store = $"motorix-billing-{Guid.NewGuid():N}";

        public BillingFixture()
        {
            SeedPlans(TestDb.CreateShared(_store, null));
            SwitchTo(null, 1, "PlatformAdmin");
        }

        public MotorixDbContext Db { get; private set; } = null!;

        public PlanService Plans { get; private set; } = null!;

        public SubscriptionService Subscriptions { get; private set; } = null!;

        public InvoiceService Invoices { get; private set; } = null!;

        public CarService Cars { get; private set; } = null!;

        public UserService Users { get; private set; } = null!;

        public ShareService Shares { get; private set; } = null!;

        public PublicMarketplaceService Marketplace { get; private set; } = null!;

        public MotorixDbContext StoreDb() => TestDb.CreateShared(_store, null);

        public void SwitchTo(long? tenantId, long userId = 1, string? role = null)
        {
            var tenantContext = new FakeTenantContext(tenantId);
            var currentUser = new FakeCurrentUser(userId, role);
            Db = TestDb.CreateShared(_store, tenantContext);
            var clock = new SystemClock();
            var showrooms = new Motorix.Modules.Identity.Services.PublicShowroomDirectory(Db);
            var cars = new PublicCarCatalog(Db);
            var guard = new SubscriptionGuard(Db);
            Plans = new PlanService(Db, clock);
            Subscriptions = new SubscriptionService(Db, clock, tenantContext, showrooms);
            Invoices = new InvoiceService(
                Db,
                clock,
                currentUser,
                [new ManualPaymentGatewayProvider()],
                Subscriptions);
            Cars = new CarService(Db, clock, tenantContext, new FakeCurrencyValidator(), guard);
            Users = new UserService(Db, clock, tenantContext, currentUser, new BCryptPasswordHasher(), guard);
            Shares = new ShareService(
                Db,
                clock,
                tenantContext,
                cars,
                showrooms,
                new Microsoft.Extensions.Caching.Memory.MemoryCache(
                    new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
                guard);
            Marketplace = new PublicMarketplaceService(cars, showrooms, guard);
        }

        /// <summary>تفعيل خطة بالكود لمستأجر (عبر التفعيل التلقائي المشترك مع الدفع).</summary>
        public async Task ActivateAsync(long tenantId, string planCode)
        {
            var planId = await PlanIdAsync(planCode);
            _ = await Subscriptions.ActivateForTenantAsync(tenantId, planId, CancellationToken.None);
        }

        public async Task<long> PlanIdAsync(string planCode) =>
            (await Plans.ListPlansAsync(CancellationToken.None)).First(p => p.Code == planCode).Id;

        /// <summary>تعطيل ميزة في خطة (اختبار بوابة الأيقونات).</summary>
        public async Task DisableFeatureAsync(string planCode, string featureCode)
        {
            var planId = await PlanIdAsync(planCode);
            var grid = await Plans.GetPlanFeaturesAsync(planId, CancellationToken.None);
            var request = new SetPlanFeaturesRequest(
                grid.Select(v => v.FeatureCode == featureCode
                    ? new PlanFeatureValueDto(v.FeatureCode, v.Type, false, v.NumericValue)
                    : v).ToList());
            _ = await Plans.SetPlanFeaturesAsync(planId, request, CancellationToken.None);
        }

        /// <summary>يشبّك الخطط والميزات من GlobalSeedData (كما في DatabaseSeeder.SeedPlansAsync).</summary>
        private static void SeedPlans(MotorixDbContext db)
        {
            foreach (var (id, name) in GlobalSeedData.CarStatuses)
            {
                db.Add(new Motorix.Modules.Dealer.Entities.CarStatuses
                {
                    Id = id,
                    Name = name,
                });
            }

            db.SaveChanges();

            var plans = new Dictionary<string, Motorix.Modules.Platform.Entities.SubscriptionPlans>();
            foreach (var (code, name) in GlobalSeedData.Plans)
            {
                var plan = new Motorix.Modules.Platform.Entities.SubscriptionPlans
                {
                    Code = code,
                    Name = name,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                db.Add(plan);
                plans[code] = plan;
            }

            var features = new Dictionary<string, Motorix.Modules.Platform.Entities.SubscriptionFeatures>();
            foreach (var (code, name, type) in GlobalSeedData.Features)
            {
                var feature = new Motorix.Modules.Platform.Entities.SubscriptionFeatures
                {
                    Code = code,
                    Name = name,
                    Type = type,
                };
                db.Add(feature);
                features[code] = feature;
            }

            db.SaveChanges();

            foreach (var (featureCode, basic, professional, business) in GlobalSeedData.PlanGrid)
            {
                var feature = features[featureCode];
                foreach (var (planCode, value) in new[] { ("basic", basic), ("professional", professional), ("business", business) })
                {
                    db.Add(new Motorix.Modules.Platform.Entities.PlanFeatures
                    {
                        PlanId = plans[planCode].Id,
                        FeatureId = feature.Id,
                        BooleanValue = feature.Type == 0 && value != 0,
                        NumericValue = feature.Type == 1 ? value : 0,
                    });
                }
            }

            db.SaveChanges();
        }
    }
}
