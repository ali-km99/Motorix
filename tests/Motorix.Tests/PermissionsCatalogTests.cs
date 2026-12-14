using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Identity;
using Motorix.BuildingBlocks.Auth;

namespace Motorix.Tests;

/// <summary>الكتالوج المعتمد: 23 أساسية + 7 مالية = 30 فريد، ومطابق للتزيين.</summary>
public class PermissionsCatalogTests
{
    [Fact]
    public void Catalog_Has30UniqueCodes()
    {
        Assert.Equal(30, PermissionCatalog.All.Length);
        Assert.Equal(30, PermissionCatalog.All.Select(p => p.Code).Distinct().Count());
    }

    [Fact]
    public void Catalog_FinancialSeven_Present()
    {
        var codes = PermissionCatalog.All.Select(p => p.Code).ToHashSet();
        foreach (var code in new[]
                 {
                     PermissionCatalog.TreasuryView, PermissionCatalog.TreasuryManage,
                     PermissionCatalog.ExchangeCreate, PermissionCatalog.PurchasesManage,
                     PermissionCatalog.CostsManage, PermissionCatalog.AccountingView,
                     PermissionCatalog.CogsAdjust,
                 })
        {
            Assert.Contains(code, codes);
        }
    }

    [Fact]
    public void Catalog_NoLegacyEditDeleteForSales()
    {
        var codes = PermissionCatalog.All.Select(p => p.Code).ToHashSet();
        Assert.DoesNotContain("SalesEdit", codes);   // GAP-06: التصحيح بدورة المستندات
        Assert.DoesNotContain("SalesDelete", codes);
    }

    [Fact]
    public async Task Seeder_MatchesCatalogExactly()
    {
        await using var db = TestDb.Create();
        await DatabaseSeeder.SeedGlobalAsync(db);
        var seeded = await db.Set<Modules.Identity.Entities.Permissions>().Select(p => p.Code).ToListAsync();
        Assert.Equal(
            PermissionCatalog.All.Select(p => p.Code).OrderBy(c => c),
            seeded.OrderBy(c => c));
    }
}
