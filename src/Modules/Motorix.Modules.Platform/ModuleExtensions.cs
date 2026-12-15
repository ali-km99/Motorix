using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Motorix.BuildingBlocks.Subscriptions;
using Motorix.Modules.Platform.Endpoints;
using Motorix.Modules.Platform.Services;

namespace Motorix.Modules.Platform;

/// <summary>وحدة المنصة (المرحلة 12): خطط/ميزات ديناميكية + اشتراكات + فواتير/دفعات + حارس الحدود.</summary>
public static class ModuleExtensions
{
    public static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ISubscriptionGuard, SubscriptionGuard>();
        services.AddSingleton<IPaymentGatewayProvider, ManualPaymentGatewayProvider>();
        return services;
    }

    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapBillingRoutes();
        return app.MapDashboardRoutes();
    }
}
