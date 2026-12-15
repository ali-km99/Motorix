using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Identity;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Dtos;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Identity.Management;
using Motorix.BuildingBlocks.Auth;

namespace Motorix.Tests;

/// <summary>إدارة المستخدمين: صلاحيات من الكتالوج + حماية المالك + الحذف الناعم.</summary>
public class UserServiceTests
{
    private static async Task<(UserService Service, Motorix.Infrastructure.Persistence.MotorixDbContext Db, long TenantId)> CreateAsync()
    {
        var db = TestDb.Create();
        await DatabaseSeeder.SeedGlobalAsync(db);
        var tenant = new Tenants
        {
            Name = "معرض",
            Slug = $"t-{Guid.NewGuid():N}"[..12],
            FunctionalCurrencyCode = "LYD",
            IsActive = true,
            Status = 1,
            VerificationStatus = 0,
            AverageRating = 0,
            ReviewCount = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        db.Set<Tenants>().Add(tenant);
        await db.SaveChangesAsync();

        var service = new UserService(
            db,
            new Motorix.Infrastructure.Time.SystemClock(),
            new FakeTenantContext(tenant.Id),
            new FakeCurrentUser(12345),
            new BCryptPasswordHasher(),
            new Motorix.BuildingBlocks.Subscriptions.AllowAllSubscriptionGuard());
        return (service, db, tenant.Id);
    }

    [Fact]
    public async Task Create_AssignsApprovedPermissionsOnly()
    {
        var (service, db, _) = await CreateAsync();
        var user = await service.CreateAsync(new CreateUserRequest(
            "staff1",
            "staff1@example.com",
            "Str0ngPass!",
            new[] { PermissionCatalog.CarsView, PermissionCatalog.TreasuryView }));

        Assert.Equal("Staff", user.Role);
        Assert.Equal(2, user.Permissions.Count);
        Assert.Equal(2, await db.Set<UserPermissions>().CountAsync(up => up.UserId == user.Id));
    }

    [Fact]
    public async Task Create_UnknownPermission_Rejected()
    {
        var (service, _, _) = await CreateAsync();
        await Assert.ThrowsAnyAsync<AppException>(() => service.CreateAsync(new CreateUserRequest(
            "staff1",
            "staff1@example.com",
            "Str0ngPass!",
            new[] { "HackedPermission" })));
    }

    [Fact]
    public async Task Update_ReplacesPermissionSet()
    {
        var (service, db, _) = await CreateAsync();
        var user = await service.CreateAsync(new CreateUserRequest(
            "staff1",
            "staff1@example.com",
            "Str0ngPass!",
            new[] { PermissionCatalog.CarsView }));

        var updated = await service.UpdateAsync(user.Id, new UpdateUserRequest(
            "new@example.com",
            true,
            new[] { PermissionCatalog.SalesView, PermissionCatalog.SalesCreate }));

        Assert.Equal("new@example.com", updated.Email);
        Assert.Equal(2, updated.Permissions.Count);
        Assert.DoesNotContain(PermissionCatalog.CarsView, updated.Permissions);
    }

    [Fact]
    public async Task Deactivate_IsSoft_AndProtectsOwnerAndSelf()
    {
        var (service, db, tenantId) = await CreateAsync();
        var staff = await service.CreateAsync(new CreateUserRequest(
            "staff1",
            "staff1@example.com",
            "Str0ngPass!",
            Array.Empty<string>()));

        await service.DeactivateAsync(staff.Id);
        Assert.False((await db.Set<Users>().SingleAsync(u => u.Id == staff.Id)).IsActive);

        // المالك لا يُعطَّل
        db.Set<Users>().Add(new Users
        {
            TenantId = tenantId,
            Username = "owner",
            Email = "o@e.com",
            PasswordHash = "x",
            Role = "Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        var owner = await db.Set<Users>().SingleAsync(u => u.Username == "owner");
        await Assert.ThrowsAnyAsync<AppException>(() => service.DeactivateAsync(owner.Id));

        // لا يُعطَّل المرء نفسه (المستخدم الحالي id=12345)
        db.Set<Users>().Add(new Users
        {
            Id = 12345,
            TenantId = tenantId,
            Username = "me",
            Email = "me@e.com",
            PasswordHash = "x",
            Role = "Staff",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        await Assert.ThrowsAnyAsync<AppException>(() => service.DeactivateAsync(12345));
    }

    [Fact]
    public async Task List_ScopedToTenantOnly()
    {
        var (service, db, tenantId) = await CreateAsync();
        await service.CreateAsync(new CreateUserRequest(
            "staff1",
            "s1@e.com",
            "Str0ngPass!",
            Array.Empty<string>()));

        // مستخدم من مستأجر آخر — لا يظهر أبداً
        db.Set<Users>().Add(new Users
        {
            TenantId = tenantId + 999,
            Username = "foreign",
            Email = "f@e.com",
            PasswordHash = "x",
            Role = "Staff",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var users = await service.ListAsync();
        Assert.DoesNotContain(users, u => u.Username == "foreign");
    }
}
