using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Identity.Entities;
using Motorix.Modules.Treasury.Entities;

namespace Motorix.Tests;

/// <summary>
/// ترحيل على DB فارغة (DoD المرحلة 0) — يتطلب SQL Server:
/// يُضبط MOTORIX_TEST_SQLSERVER على سلسلة اتصال (ينشئ الاختبار قاعدة فريدة).
/// يُتجاوز بصمت محلياً إذا لم تُضبط المتغيّرة.
/// </summary>
[Trait("Category", "Integration")]
public class DatabaseMigrationTests
{
    [Fact]
    public async Task Migrate_OnEmptyDatabase_Creates55Tables_Seeds_AndProvisions()
    {
        var baseConn = Environment.GetEnvironmentVariable("MOTORIX_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(baseConn))
        {
            return; // لا يوجد SQL Server في هذه البيئة
        }

        var cb = new SqlConnectionStringBuilder(baseConn)
        {
            InitialCatalog = $"MotorixTests_{Guid.NewGuid():N}",
        };
        var options = new DbContextOptionsBuilder<MotorixDbContext>()
            .UseSqlServer(cb.ConnectionString)
            .Options;

        await using var db = new MotorixDbContext(options);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync();
                break;
            }
            catch (Exception) when (attempt < 29)
            {
                await Task.Delay(2000); // انتظار جاهزية حاوية SQL Server
            }
        }

        var tableCount = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE is_ms_shipped = 0 AND name <> '__EFMigrationsHistory'")
            .SingleAsync();
        Assert.Equal(55, tableCount);

        await DatabaseSeeder.SeedGlobalAsync(db);
        Assert.Equal(9, await db.Set<Currencies>().CountAsync());

        var tenant = new Tenants
        {
            Name = "معرض التكامل",
            Slug = $"it-{Guid.NewGuid():N}"[..12],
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
        await new TenantProvisionerService(db).ProvisionAsync(tenant.Id);
        Assert.Equal(11, await db.Set<ChartOfAccounts>().CountAsync(c => c.TenantId == tenant.Id));

        await db.Database.EnsureDeletedAsync();
    }
}
