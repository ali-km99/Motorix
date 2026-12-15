using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Sharing;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Dealer.Services;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Identity.Services;
using Motorix.Modules.Marketplace.Dtos;
using Motorix.Modules.Marketplace.Services;
using Xunit;

namespace Motorix.Tests;

/// <summary>
/// المرحلة 11 — الثقة والتحليلات: تقييمات (رد مرة واحدة + متوسط تلقائي)، بلاغات (تحقيق/سحب/رفض)،
/// توثيق (شارة)، أحداث (مشاهدة/اتصال/واتساب)، QR/مشاركات (مسار موحَّد — B5) + تعقيم وحدود.
/// </summary>
public sealed class MarketplaceTrustTests
{
    [Fact]
    public async Task Review_Create_ReplyOnce_AutoAverage_DuplicateRejected()
    {
        var fx = new TrustFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: true);
        AddShowroom(db, 2, "other", "معرض آخر", "بنغازي", verified: false);

        // تقييمان من مستخدمين مختلفين → متوسط تلقائي
        fx.SwitchTo(2, 101, "MarketplaceUser");
        var first = await fx.Reviews.CreateAsync("auto-tripoli", new CreateReviewRequest(5, "ممتاز"), CancellationToken.None);
        Assert.Equal(5, first.Rating);

        fx.SwitchTo(2, 102, "MarketplaceUser");
        _ = await fx.Reviews.CreateAsync("auto-tripoli", new CreateReviewRequest(3, "جيد"), CancellationToken.None);

        var tenant = fx.StoreDb().Set<Tenants>().First(t => t.Id == 1);
        Assert.Equal(2, tenant.ReviewCount);
        Assert.Equal(4m, tenant.AverageRating);

        // تقييم مكرر من نفس المستخدم = 409
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Reviews.CreateAsync("auto-tripoli", new CreateReviewRequest(1, "مكرر"), CancellationToken.None));

        // رد المعرض مرة واحدة فقط
        fx.SwitchTo(1, 500, "Owner");
        var replied = await fx.Reviews.ReplyAsync(first.Id, new ReplyReviewRequest("شكراً"), CancellationToken.None);
        Assert.Equal("شكراً", replied.DealerReply);
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Reviews.ReplyAsync(first.Id, new ReplyReviewRequest("رد ثانٍ"), CancellationToken.None));

        // معرض آخر لا يرد على تقييم معرضنا (فلاتر العزل)
        fx.SwitchTo(2, 600, "Owner");
        await Assert.ThrowsAsync<NotFoundException>(() =>
            fx.Reviews.ReplyAsync(first.Id, new ReplyReviewRequest("اختراق"), CancellationToken.None));
    }

    [Fact]
    public async Task Report_SubmitAnonymous_HandleWorkflow_WithdrawPausesListing()
    {
        var fx = new TrustFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: true);
        var car = AddCar(db, 1, "bad-car", "كيا", "سيراتو", 2021, 500m);

        // تقديم مفتوح للزوار + رفض سبب غير معروف
        fx.SwitchTo(null, 1, null);
        var report = await fx.Reports.SubmitAsync("bad-car", new SubmitReportRequest(ReportReason.FakePrice, "سعر وهمي", "0910000000", null), CancellationToken.None);
        Assert.Equal(ReportStatus.New, report.Status);
        await Assert.ThrowsAsync<AppValidationException>(() =>
            fx.Reports.SubmitAsync("bad-car", new SubmitReportRequest(99, null, null, null), CancellationToken.None));

        // سحب الإعلان: البلاغ يُغلق والإعلان يتوقف (Paused — قابل للعكس)
        fx.SwitchTo(null, 7, "PlatformAdmin");
        var handled = await fx.Reports.HandleAsync(report.Id, new HandleReportRequest("withdraw", "إغلاق"), CancellationToken.None);
        Assert.Equal(ReportStatus.ListingWithdrawn, handled.Status);
        Assert.Equal(2, fx.StoreDb().Set<Cars>().First(c => c.Id == car.Id).ListingStatus);

        // ثم رفض بلاغ آخر لا يوقف شيئاً
        fx.SwitchTo(null, 1, null);
        var second = await fx.Reports.SubmitAsync("bad-car", new SubmitReportRequest(ReportReason.OffensiveContent, null, null, null), CancellationToken.None);
        fx.SwitchTo(null, 7, "PlatformAdmin");
        var rejected = await fx.Reports.HandleAsync(second.Id, new HandleReportRequest("reject", "لا مخالفة"), CancellationToken.None);
        Assert.Equal(ReportStatus.Rejected, rejected.Status);
        Assert.Equal(2, fx.StoreDb().Set<Cars>().First(c => c.Id == car.Id).ListingStatus);
    }

    [Fact]
    public async Task Verification_SubmitApprove_BadgeFlow()
    {
        var fx = new TrustFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: false);

        // طلب بمستند → قيد الانتظار + حالة المستأجر تتحدث
        fx.SwitchTo(1, 500, "Owner");
        var request = await fx.Verification.SubmitAsync(
            new SubmitVerificationRequest("ملف الشركة", [new VerificationDocumentSpec("سجل تجاري", "https://files/cr.pdf")]),
            CancellationToken.None);
        Assert.Equal(VerificationRequestStatus.Pending, request.Status);
        Assert.Single(request.Documents);

        // طلب ثانٍ أثناء المعلق = 409
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Verification.SubmitAsync(new SubmitVerificationRequest(null, [new VerificationDocumentSpec("x", "https://f/x")]), CancellationToken.None));

        // اعتماد المنصة → شارة (Tenants.VerificationStatus=موثوق)
        fx.SwitchTo(null, 9, "PlatformAdmin");
        var approved = await fx.Verification.ApproveAsync(request.Id, CancellationToken.None);
        Assert.Equal(VerificationRequestStatus.Approved, approved.Status);
        Assert.Equal(2, fx.StoreDb().Set<Tenants>().First(t => t.Id == 1).VerificationStatus);
    }

    [Fact]
    public async Task Verification_Reject_RequiresReason()
    {
        var fx = new TrustFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: false);

        fx.SwitchTo(1, 500, "Owner");
        var request = await fx.Verification.SubmitAsync(
            new SubmitVerificationRequest(null, [new VerificationDocumentSpec("هوية", "https://files/id.pdf")]),
            CancellationToken.None);

        fx.SwitchTo(null, 9, "PlatformAdmin");
        await Assert.ThrowsAsync<AppValidationException>(() => fx.Verification.RejectAsync(request.Id, "  ", CancellationToken.None));
        var rejected = await fx.Verification.RejectAsync(request.Id, "مستندات غير واضحة", CancellationToken.None);
        Assert.Equal(VerificationRequestStatus.Rejected, rejected.Status);
        Assert.Equal("مستندات غير واضحة", rejected.RejectionReason);
        Assert.Equal(3, fx.StoreDb().Set<Tenants>().First(t => t.Id == 1).VerificationStatus);
    }

    [Fact]
    public async Task Events_Track_And_TenantStats()
    {
        var fx = new TrustFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: true);
        AddCar(db, 1, "tracked", "كيا", "سيراتو", 2021, 500m);

        fx.SwitchTo(null, 1, null);
        await fx.Events.TrackAsync("tracked", new TrackEventRequest(MarketplaceEventType.View), "1.1.1.1", "ua", CancellationToken.None);
        await fx.Events.TrackAsync("tracked", new TrackEventRequest(MarketplaceEventType.Contact), "1.1.1.1", "ua", CancellationToken.None);
        await fx.Events.TrackAsync("tracked", new TrackEventRequest(MarketplaceEventType.Whatsapp), "1.1.1.1", "ua", CancellationToken.None);
        await Assert.ThrowsAsync<AppValidationException>(() =>
            fx.Events.TrackAsync("tracked", new TrackEventRequest(5), null, null, CancellationToken.None));

        fx.SwitchTo(1, 500, "Owner");
        var stats = await fx.Events.GetStatsAsync(CancellationToken.None);
        Assert.Equal(1, stats.Views);
        Assert.Equal(1, stats.Contacts);
        Assert.Equal(1, stats.WhatsappClicks);
    }

    [Fact]
    public async Task Share_Create_PageContact_Expire_B5Path()
    {
        var fx = new TrustFixture();
        var db = fx.StoreDb();
        AddShowroom(db, 1, "auto-tripoli", "أوتو تريبولي", "تريبولي", verified: true);
        AddCar(db, 1, "shared-car", "كيا", "سيراتو", 2021, 500m, notes: "تكلفة سرية", vin: "SECRETVIN123456789");

        fx.SwitchTo(1, 500, "Owner");

        // إنشاء مشاركة (ملكية) + المسار من ShareLinks فقط (B5)
        var share = await fx.Shares.CreateAsync(1, "https://wa.me/218910000000", null, CancellationToken.None);
        Assert.Equal(ShareLinks.Share(share.Token), share.Path);

        // مشاركة لسيارة غير موجودة = 404
        await Assert.ThrowsAsync<NotFoundException>(() => fx.Shares.CreateAsync(999, null, null, CancellationToken.None));

        // الصفحة العامة: تُسجَّل مشاهدة + بيانات معقَّمة (لا Notes/VIN)
        fx.SwitchTo(null, 1, null);
        var page = await fx.Shares.GetPageAsync(share.Token, "1.2.3.4", "ua", CancellationToken.None);
        Assert.Equal(ShareLinks.Share(share.Token), page.SharePath);
        var json = JsonSerializer.Serialize(page);
        Assert.DoesNotContain("SECRETVIN", json);
        Assert.DoesNotContain("Notes", json);
        Assert.DoesNotContain("تكلفة", json);
        Assert.Equal(1, fx.StoreDb().Set<Modules.Marketplace.Entities.PublicShares>().First(s => s.Id == share.Id).ViewsCount);

        // نموذج تواصل + قراءته (إدارة)
        await fx.Shares.SubmitContactAsync(share.Token, new ContactSubmissionRequest("أحمد", "0912345678", "مهتم بالسيارة"), CancellationToken.None);
        fx.SwitchTo(1, 500, "Owner");
        var contacts = await fx.Shares.GetContactsAsync(share.Id, CancellationToken.None);
        Assert.Equal("أحمد", Assert.Single(contacts).Name);

        // انتهاء الصلاحية = 404
        var expired = await fx.Shares.CreateAsync(1, null, DateTime.UtcNow.AddMinutes(-1), CancellationToken.None);
        await Assert.ThrowsAsync<NotFoundException>(() => fx.Shares.GetPageAsync(expired.Token, null, null, CancellationToken.None));
    }

    [Fact]
    public void Qr_UsesUnifiedSharePaths()
    {
        // B5: المسارات تُولَّد من مسار واحد فقط + اختبار يمنع الانحراف
        Assert.Equal("/share/abc", ShareLinks.Share("abc"));
        Assert.Equal("/cars/my-car", ShareLinks.Car("my-car"));
        Assert.Equal("/showrooms/my-showroom", ShareLinks.Showroom("my-showroom"));
        Assert.Equal("https://x.ly/share/abc", ShareLinks.Absolute("https://x.ly/", ShareLinks.Share("abc")));

        // QR يُرمّز الرابط الموحَّد (SVG)
        var svg = new QrCodeService().RenderSvg(ShareLinks.Absolute("https://x.ly", ShareLinks.Car("my-car")));
        Assert.Contains("svg", svg);
    }

    private static Tenants AddShowroom(MotorixDbContext db, long id, string slug, string name, string city, bool verified = true, bool active = true)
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
        };
        db.Add(tenant);
        db.SaveChanges();
        return tenant;
    }

    private static Cars AddCar(
        MotorixDbContext db,
        long tenantId,
        string slug,
        string brand,
        string model,
        int year,
        decimal? price,
        int listingStatus = 1,
        string? notes = null,
        string? vin = null)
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
            ListingStatus = listingStatus,
            Slug = slug,
            PublishedAt = DateTime.UtcNow,
            Notes = notes,
            VinNumber = vin,
        };
        db.Add(car);
        db.SaveChanges();
        return car;
    }

    /// <summary>
    /// متجر InMemory مشترك + سياقات قابلة للتبديل (فلاتر المستأجر تُثبَّت عند بناء السياق —
    /// نفس نمط اختبارات العزل).
    /// </summary>
    private sealed class TrustFixture
    {
        private readonly string _store = $"motorix-trust-{Guid.NewGuid():N}";

        public TrustFixture()
        {
            SwitchTo(null, 1, null);
        }

        public MotorixDbContext Db { get; private set; } = null!;

        public ReviewService Reviews { get; private set; } = null!;

        public ReportService Reports { get; private set; } = null!;

        public VerificationService Verification { get; private set; } = null!;

        public EventService Events { get; private set; } = null!;

        public ShareService Shares { get; private set; } = null!;

        /// <summary>سياق بلا مستأجر لقراءة الحقيقة (بلا فلاتر) في التأكيدات.</summary>
        public MotorixDbContext StoreDb() => TestDb.CreateShared(_store, null);

        public void SwitchTo(long? tenantId, long userId, string? role)
        {
            var tenantContext = new FakeTenantContext(tenantId);
            var currentUser = new FakeCurrentUser(userId, role);
            Db = TestDb.CreateShared(_store, tenantContext);
            var clock = new SystemClock();
            var cars = new PublicCarCatalog(Db);
            var showrooms = new PublicShowroomDirectory(Db);
            var cache = new MemoryCache(new MemoryCacheOptions());
            Reviews = new ReviewService(Db, clock, currentUser, tenantContext, showrooms);
            Reports = new ReportService(Db, clock, currentUser, cars);
            Verification = new VerificationService(Db, clock, tenantContext, currentUser, showrooms);
            Events = new EventService(Db, clock, tenantContext, cars);
            Shares = new ShareService(Db, clock, tenantContext, cars, showrooms, cache, new Motorix.BuildingBlocks.Subscriptions.AllowAllSubscriptionGuard());
        }
    }
}
