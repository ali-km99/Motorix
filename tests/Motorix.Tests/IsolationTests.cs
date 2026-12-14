using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Treasury.Entities;

namespace Motorix.Tests;

/// <summary>
/// عزل المستأجرين (01 §3.1 + DoD المرحلة الأولى): Global Query Filters على متجر InMemory مشترك —
/// سياق المستأجر لا يرى ولا يعدّل بيانات غير مستأجره أبداً.
/// </summary>
public class IsolationTests
{
    private static async Task<(long TenantA, long TenantB, long UserA, long UserB)> SeedSharedAsync(string store)
    {
        await using var seed = TestDb.CreateShared(store);
        var tenantA = new Tenants
        {
            Name = "A",
            Slug = "tenant-a",
            FunctionalCurrencyCode = "LYD",
            IsActive = true,
            Status = 1,
            VerificationStatus = 0,
            AverageRating = 0,
            ReviewCount = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        var tenantB = new Tenants
        {
            Name = "B",
            Slug = "tenant-b",
            FunctionalCurrencyCode = "KRW",
            IsActive = true,
            Status = 1,
            VerificationStatus = 0,
            AverageRating = 0,
            ReviewCount = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        seed.Set<Tenants>().AddRange(tenantA, tenantB);
        await seed.SaveChangesAsync();

        var userA = new Users
        {
            TenantId = tenantA.Id,
            Username = "user-a",
            Email = "a@e.com",
            PasswordHash = "x",
            Role = "Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        var userB = new Users
        {
            TenantId = tenantB.Id,
            Username = "user-b",
            Email = "b@e.com",
            PasswordHash = "x",
            Role = "Owner",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        seed.Set<Users>().AddRange(userA, userB);
        seed.Set<Currencies>().AddRange(
            new Currencies { Code = "LYD", Name = "دينار ليبي", MinorUnits = 3, IsActive = true },
            new Currencies { Code = "KRW", Name = "وون كوري", MinorUnits = 0, IsActive = true });
        await seed.SaveChangesAsync();

        return (tenantA.Id, tenantB.Id, userA.Id, userB.Id);
    }

    [Fact]
    public async Task TenantContext_SeesOwnRowsOnly()
    {
        var store = $"iso-{Guid.NewGuid():N}";
        var (tenantA, _, userA, userB) = await SeedSharedAsync(store);

        await using var dbA = TestDb.CreateShared(store, new FakeTenantContext(tenantA));
        var users = await dbA.Set<Users>().ToListAsync();
        Assert.Single(users);
        Assert.Equal(userA, users[0].Id);

        Assert.Null(await dbA.Set<Users>().FirstOrDefaultAsync(u => u.Id == userB));
        Assert.Single(await dbA.Set<Tenants>().ToListAsync()); // فلتر Tenants: x.Id == _tenantId
    }

    [Fact]
    public async Task CrossTenantWrite_ImpossibleThroughFilteredContext()
    {
        var store = $"iso-{Guid.NewGuid():N}";
        var (tenantA, _, _, userB) = await SeedSharedAsync(store);

        await using var dbA = TestDb.CreateShared(store, new FakeTenantContext(tenantA));

        // لا عثور على كيان الأخر => لا تعديل ممكن عبر المسار المفلتر
        Assert.Null(await dbA.Set<Users>().FirstOrDefaultAsync(u => u.Id == userB));

        // محاولة حقن TenantId أجنبي في كيان جديد تُحبط بفلتر الاستعلام عند القراءة اللاحقة
        dbA.Set<ChartOfAccounts>().Add(new ChartOfAccounts
        {
            TenantId = 999,
            Code = "9999",
            Name = "قرصنة",
            AccountType = 0,
            NormalSide = 0,
            IsSystem = false,
            IsActive = true,
        });
        await dbA.SaveChangesAsync();
        Assert.Empty(await dbA.Set<ChartOfAccounts>().ToListAsync());
    }

    [Fact]
    public async Task UnfilteredContext_SeesEverything_ForSeeding()
    {
        var store = $"iso-{Guid.NewGuid():N}";
        await SeedSharedAsync(store);

        await using var db = TestDb.CreateShared(store);
        Assert.Equal(2, await db.Set<Users>().CountAsync());
        Assert.Equal(2, await db.Set<Tenants>().CountAsync());
    }
}
