using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Infrastructure.Reference;
using Motorix.Modules.Finance.Entities;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Dtos;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Tests;

/// <summary>دورة المصادقة الكاملة: تسجيل المعرض + الدخول + التدوير + الخروج.</summary>
public class AuthServiceTests
{
    private static AuthService Create(Motorix.Infrastructure.Persistence.MotorixDbContext db, long? currentUserId = null) =>
        new(
            db,
            new SystemClock(),
            new FakeCurrentUser(currentUserId),
            new BCryptPasswordHasher(),
            new TokenService(new JwtOptions { SecretKey = "unit-test-secret-key-with-at-least-32-characters" }, new SystemClock()),
            new TenantProvisionerService(db),
            new CurrencyValidator(db));

    private static async Task<(AuthService Service, Motorix.Infrastructure.Persistence.MotorixDbContext Db)> CreateAsync()
    {
        var db = TestDb.Create();
        await DatabaseSeeder.SeedGlobalAsync(db);
        return (Create(db), db);
    }

    private static RegisterRequest NewRegister(string slug) =>
        new("معرض النخبة", slug, "lyd", "owner1", "owner@example.com", "Str0ngPass!");

    [Fact]
    public async Task Register_CreatesTenantOwnerAndProvisioning()
    {
        var (service, db) = await CreateAsync();
        var tokens = await service.RegisterAsync(NewRegister($"t-{Guid.NewGuid():N}"[..12]));

        Assert.False(string.IsNullOrEmpty(tokens.AccessToken));
        var tenant = await db.Set<Tenants>().SingleAsync();
        Assert.Equal("LYD", tenant.FunctionalCurrencyCode);
        var owner = await db.Set<Users>().SingleAsync();
        Assert.Equal("Owner", owner.Role);
        Assert.Equal(tenant.Id, owner.TenantId);
        Assert.Equal(11, await db.Set<ChartOfAccounts>().CountAsync(c => c.TenantId == tenant.Id));
        Assert.Equal(8, await db.Set<ExpenseCategories>().CountAsync(e => e.TenantId == tenant.Id));
        Assert.Equal(1, await db.Set<AccountingPeriods>().CountAsync(p => p.TenantId == tenant.Id));
    }

    [Fact]
    public async Task Register_DuplicateSlug_Rejected()
    {
        var (service, _) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await service.RegisterAsync(NewRegister(slug));
        await Assert.ThrowsAsync<ConflictException>(() => service.RegisterAsync(NewRegister(slug)));
    }

    [Fact]
    public async Task Register_UnknownCurrency_Rejected()
    {
        var (service, _) = await CreateAsync();
        var request = NewRegister($"t-{Guid.NewGuid():N}"[..12]) with { FunctionalCurrencyCode = "XXX" };
        await Assert.ThrowsAnyAsync<AppException>(() => service.RegisterAsync(request));
    }

    [Fact]
    public async Task Login_WrongPassword_Rejected()
    {
        var (service, _) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await service.RegisterAsync(NewRegister(slug));

        await Assert.ThrowsAnyAsync<AppException>(() => service.LoginAsync(
            new LoginRequest(slug, "owner1", "WrongPass123")));
    }

    [Fact]
    public async Task Login_ReturnsTokens()
    {
        var (service, _) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await service.RegisterAsync(NewRegister(slug));

        var tokens = await service.LoginAsync(new LoginRequest(slug, "owner1", "Str0ngPass!"));
        Assert.False(string.IsNullOrEmpty(tokens.AccessToken));
        Assert.False(string.IsNullOrEmpty(tokens.RefreshToken));
    }

    [Fact]
    public async Task Refresh_Rotates_AndRejectsOldToken()
    {
        var (anonymous, db) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await anonymous.RegisterAsync(NewRegister(slug));
        var first = await anonymous.LoginAsync(new LoginRequest(slug, "owner1", "Str0ngPass!"));
        var owner = await db.Set<Users>().SingleAsync(u => u.Username == "owner1");
        var bound = Create(db, owner.Id);

        var rotated = await bound.RefreshAsync(new RefreshRequest(first.RefreshToken));
        Assert.NotEqual(first.RefreshToken, rotated.RefreshToken);

        // الرمز القديم مرفوض بعد التدوير
        await Assert.ThrowsAnyAsync<AppException>(() => bound.RefreshAsync(new RefreshRequest(first.RefreshToken)));
    }

    [Fact]
    public async Task Logout_InvalidatesRefreshToken()
    {
        var (anonymous, db) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await anonymous.RegisterAsync(NewRegister(slug));
        var tokens = await anonymous.LoginAsync(new LoginRequest(slug, "owner1", "Str0ngPass!"));
        var owner = await db.Set<Users>().SingleAsync(u => u.Username == "owner1");
        var bound = Create(db, owner.Id);

        await bound.LogoutAsync();
        Assert.Null((await db.Set<Users>().SingleAsync(u => u.Id == owner.Id)).RefreshToken);
        await Assert.ThrowsAnyAsync<AppException>(() => bound.RefreshAsync(new RefreshRequest(tokens.RefreshToken)));
    }

    [Fact]
    public async Task ChangePassword_RequiresCurrent_AndInvalidatesSessions()
    {
        var (anonymous, db) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await anonymous.RegisterAsync(NewRegister(slug));
        var tokens = await anonymous.LoginAsync(new LoginRequest(slug, "owner1", "Str0ngPass!"));
        var owner = await db.Set<Users>().SingleAsync(u => u.Username == "owner1");
        var bound = Create(db, owner.Id);

        await bound.ChangePasswordAsync(new ChangePasswordRequest("Str0ngPass!", "NewStr0ngPass!"));
        await Assert.ThrowsAnyAsync<AppException>(() => bound.ChangePasswordAsync(new ChangePasswordRequest("Str0ngPass!", "ThirdPass123!")));

        // كلمة المرور الجديدة تعمل + الجلسات القديمة مرفوضة
        var fresh = await anonymous.LoginAsync(new LoginRequest(slug, "owner1", "NewStr0ngPass!"));
        Assert.False(string.IsNullOrEmpty(fresh.AccessToken));
        await Assert.ThrowsAnyAsync<AppException>(() => bound.RefreshAsync(new RefreshRequest(tokens.RefreshToken)));
    }

    [Fact]
    public async Task Me_ReturnsIdentityAndPermissions()
    {
        var (anonymous, db) = await CreateAsync();
        var slug = $"t-{Guid.NewGuid():N}"[..12];
        await anonymous.RegisterAsync(NewRegister(slug));
        var owner = await db.Set<Users>().SingleAsync(u => u.Username == "owner1");
        var bound = Create(db, owner.Id);

        var me = await bound.MeAsync();
        Assert.Equal("Owner", me.Role);
        Assert.Equal("owner1", me.Username);
        Assert.Equal("LYD", me.FunctionalCurrencyCode);
    }
}
