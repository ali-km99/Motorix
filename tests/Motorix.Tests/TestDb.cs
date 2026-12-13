using Microsoft.EntityFrameworkCore;
using Motorix.Infrastructure.Persistence;

namespace Motorix.Tests;

/// <summary>قاعدة InMemory فريدة لكل اختبار (01 §4: EF InMemory).</summary>
public static class TestDb
{
    public static MotorixDbContext Create()
    {
        var options = new DbContextOptionsBuilder<MotorixDbContext>()
            .UseInMemoryDatabase($"motorix-{Guid.NewGuid():N}")
            .Options;
        return new MotorixDbContext(options);
    }
}
