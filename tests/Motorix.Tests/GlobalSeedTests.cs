using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Platform.Entities;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Tests;

public class GlobalSeedTests
{
    [Fact]
    public async Task SeedGlobal_ProvidesDocumentedReferenceData()
    {
        await using var db = TestDb.Create();
        await DatabaseSeeder.SeedGlobalAsync(db);

        Assert.Equal(9, await db.Set<Currencies>().CountAsync());
        Assert.Equal(3, (await db.Set<Currencies>().SingleAsync(c => c.Code == "LYD")).MinorUnits);
        Assert.Equal(0, (await db.Set<Currencies>().SingleAsync(c => c.Code == "KRW")).MinorUnits);
        Assert.Equal(0, (await db.Set<Currencies>().SingleAsync(c => c.Code == "JPY")).MinorUnits);

        Assert.Equal(4, await db.Set<CarStatuses>().CountAsync());

        // مصفوفة الصلاحيات المعتمدة (31 — ملحق 9) — المطابقة التفصيلية في PermissionsCatalogTests
        var codes = await db.Set<Permissions>().Select(p => p.Code).ToListAsync();
        Assert.Equal(31, codes.Count);
        Assert.Contains("CogsAdjust", codes);
        Assert.Contains("TreasuryView", codes);
        Assert.Contains("CarsView", codes);

        Assert.Equal(3, await db.Set<SubscriptionPlans>().CountAsync());
        Assert.Equal(6, await db.Set<SubscriptionFeatures>().CountAsync());
        Assert.Equal(18, await db.Set<PlanFeatures>().CountAsync());
    }

    [Fact]
    public async Task SeedGlobal_IsIdempotent()
    {
        await using var db = TestDb.Create();
        await DatabaseSeeder.SeedGlobalAsync(db);
        await DatabaseSeeder.SeedGlobalAsync(db);
        Assert.Equal(9, await db.Set<Currencies>().CountAsync());
        Assert.Equal(18, await db.Set<PlanFeatures>().CountAsync());
    }
}
