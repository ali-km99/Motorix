using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Motorix.Infrastructure.Persistence;

namespace Motorix.Infrastructure.Design;

/// <summary>مصنع وقت التصميم لأدوات dotnet-ef (لا يتصل بقاعدة بيانات).</summary>
public sealed class MotorixDbContextFactory : IDesignTimeDbContextFactory<MotorixDbContext>
{
    public MotorixDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MotorixDbContext>()
            .UseSqlServer("Server=localhost;Database=MotorixDesign;TrustServerCertificate=True;Encrypt=False")
            .Options;
        return new MotorixDbContext(options);
    }
}
