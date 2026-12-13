using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Platform.Entities;
using Motorix.Modules.Treasury.Entities;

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

        var codes = await db.Set<Permissions>().Select(p => p.Code).ToListAsync();
        foreach (var expected in new[]
                 {
                     "TreasuryView", "TreasuryManage", "ExchangeCreate", "PurchasesManage",
                     "CostsManage", "AccountingView", "CogsAdjust", "SalesView", "SalesCreate",
                 })
        {
            Assert.Contains(expected, codes);
        }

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
