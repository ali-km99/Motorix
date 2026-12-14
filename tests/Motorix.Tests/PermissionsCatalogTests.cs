using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Identity;
using Motorix.BuildingBlocks.Auth;

namespace Motorix.Tests;

/// <summary>الكتالوج المعتمد: 23 أساسية + 8 مالية = 31 فريد (قرار 1 — ملحق 9)، ومطابق للتزيين.</summary>
public class PermissionsCatalogTests
{
    [Fact]
    public void Catalog_Has31UniqueCodes()
    {
        Assert.Equal(31, PermissionCatalog.All.Length);
        Assert.Equal(31, PermissionCatalog.All.Select(p => p.Code).Distinct().Count());
    }

    [Fact]
    public void Catalog_FinancialEight_Present()
    {
        var codes = PermissionCatalog.All.Select(p => p.Code).ToHashSet();
        foreach (var code in new[]
                 {
                     PermissionCatalog.TreasuryView, PermissionCatalog.TreasuryManage,
                     PermissionCatalog.ExchangeCreate, PermissionCatalog.PurchasesManage,
                     PermissionCatalog.CostsManage, PermissionCatalog.AccountingView,
                     PermissionCatalog.CogsAdjust, PermissionCatalog.PeriodClose,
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
