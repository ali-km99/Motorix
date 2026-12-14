using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Constants;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Tests;

public class TenantProvisionTests
{
    private static Tenants NewTenant() => new()
    {
        Name = "معرض الاختبار",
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

    [Fact]
    public async Task Provision_CreatesChartPeriodAndCategories()
    {
        await using var db = TestDb.Create();
        var tenant = NewTenant();
        db.Set<Tenants>().Add(tenant);
        await db.SaveChangesAsync();

        await new TenantProvisionerService(db).ProvisionAsync(tenant.Id);

        var chart = await db.Set<ChartOfAccounts>().Where(c => c.TenantId == tenant.Id).ToListAsync();
        Assert.Equal(11, chart.Count);
        Assert.All(chart, a => Assert.True(a.IsSystem));
        Assert.Contains(chart, a => a.Code == "1000" && a.AccountType == 0 && a.NormalSide == 0);
        Assert.Contains(chart, a => a.Code == "2000" && a.AccountType == 1 && a.NormalSide == 1);
        Assert.Contains(chart, a => a.Code == "6200"); // فروقات عملة محققة
        Assert.Contains(chart, a => a.Code == "6300"); // فروقات عملة غير محققة

        var period = await db.Set<AccountingPeriods>().SingleAsync(p => p.TenantId == tenant.Id);
        Assert.Equal(DateTime.UtcNow.ToString("yyyy-MM"), period.PeriodKey);
        Assert.Equal((int)AccountingPeriodStatus.Open, period.Status);

        Assert.Equal(8, await db.Set<ExpenseCategories>().CountAsync(e => e.TenantId == tenant.Id));
    }

    [Fact]
    public async Task Provision_IsIdempotent()
    {
        await using var db = TestDb.Create();
        var tenant = NewTenant();
        db.Set<Tenants>().Add(tenant);
        await db.SaveChangesAsync();

        await new TenantProvisionerService(db).ProvisionAsync(tenant.Id);
        await new TenantProvisionerService(db).ProvisionAsync(tenant.Id);

        Assert.Equal(11, await db.Set<ChartOfAccounts>().CountAsync(c => c.TenantId == tenant.Id));
        Assert.Equal(1, await db.Set<AccountingPeriods>().CountAsync(p => p.TenantId == tenant.Id));
        Assert.Equal(8, await db.Set<ExpenseCategories>().CountAsync(e => e.TenantId == tenant.Id));
    }
}
