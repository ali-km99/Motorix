using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.Infrastructure.Persistence;

namespace Motorix.Tests;

/// <summary>
/// قاعدة InMemory فريدة لكل اختبار (01 §4: EF InMemory)،
/// ومتجر مشترك لاختبارات العزل (فلاتر المستأجر على نفس المتجر).
/// </summary>
public static class TestDb
{
    public static MotorixDbContext Create(ITenantContext? tenantContext = null)
    {
        var options = new DbContextOptionsBuilder<MotorixDbContext>()
            .UseInMemoryDatabase($"motorix-{Guid.NewGuid():N}")
            .Options;
        return new MotorixDbContext(options, tenantContext);
    }

    /// <summary>يفتح اتصالاً على متجر InMemory مشترك — لاختبار العزل بين مستأجرين.</summary>
    public static MotorixDbContext CreateShared(string storeName, ITenantContext? tenantContext = null)
    {
        var options = new DbContextOptionsBuilder<MotorixDbContext>()
            .UseInMemoryDatabase(storeName)
            .Options;
        return new MotorixDbContext(options, tenantContext);
    }
}
