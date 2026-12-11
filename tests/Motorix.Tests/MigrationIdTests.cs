using System.Reflection;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Motorix.Infrastructure.Persistence.Migrations;

namespace Motorix.Tests;

public class MigrationIdTests
{
    [Fact]
    public void InitialCreate_AttributeMatchesMigrationIds()
    {
        var attr = typeof(InitialCreate).GetCustomAttribute<MigrationAttribute>();
        Assert.NotNull(attr);
        Assert.Equal(MigrationIds.InitialCreate, attr!.Id);
    }

    [Fact]
    public void InitialCreate_BelongsToMotorixDbContext()
    {
        var attr = typeof(InitialCreate).GetCustomAttribute<DbContextAttribute>();
        Assert.NotNull(attr);
        Assert.Equal(typeof(Motorix.Infrastructure.Persistence.MotorixDbContext), attr!.ContextType);
    }
}
