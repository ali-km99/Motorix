using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Motorix.Modules.Marketplace.Endpoints;
using Motorix.Modules.Marketplace.Services;

namespace Motorix.Modules.Marketplace;

/// <summary>وحدة السوق العام (المرحلة 10): بحث متقدم، صفحات عامة عبر slug، دليل معارض، سيارات مميزة.</summary>
public static class ModuleExtensions
{
    public static IServiceCollection AddMarketplaceModule(this IServiceCollection services)
    {
        services.AddScoped<IPublicMarketplaceService, PublicMarketplaceService>();
        return services;
    }

    public static IEndpointRouteBuilder MapMarketplaceEndpoints(this IEndpointRouteBuilder app) =>
        app.MapMarketplaceRoutes();
}
