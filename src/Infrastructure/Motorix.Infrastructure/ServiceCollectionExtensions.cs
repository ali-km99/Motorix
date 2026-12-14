using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Persistence.Seed;
using Motorix.Infrastructure.Reference;
using Motorix.Infrastructure.Time;

namespace Motorix.Infrastructure;

/// <summary>تسجيل خدمات البنية التحتية (EF Core 10 + SQL Server).</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMotorixInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<MotorixDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<MotorixDbContext>());
        services.AddScoped<ITenantProvisioner, TenantProvisionerService>();
        services.AddScoped<ICurrencyValidator, CurrencyValidator>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IDocumentNumbering, DocumentNumberingService>();
        services.AddScoped<ITenantProfile, TenantProfile>();
        return services;
    }
}
