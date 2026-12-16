using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Motorix.Modules.Marketplace.Endpoints;
using Motorix.Modules.Marketplace.Services;

namespace Motorix.Modules.Marketplace;

/// <summary>وحدة السوق العام (المرحلة 10–11): بحث/صفحات عامة + ثقة (تقييمات/بلاغات/توثيق) + أحداث/QR/مشاركات.</summary>
public static class ModuleExtensions
{
    public static IServiceCollection AddMarketplaceModule(this IServiceCollection services)
    {
        // مطلوب لـ ShareService (ذاكرة التخزين المؤقت للمشاركات) — آمن مكرراً.
        services.AddMemoryCache();
        services.AddScoped<IPublicMarketplaceService, PublicMarketplaceService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IVerificationService, VerificationService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IShareService, ShareService>();
        services.AddSingleton<IQrCodeService, QrCodeService>();
        services.AddScoped<Motorix.BuildingBlocks.Catalog.IMarketplaceAdminStats, MarketplaceAdminStats>();
        return services;
    }

    public static IEndpointRouteBuilder MapMarketplaceEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapMarketplaceRoutes();
        return app.MapTrustRoutes();
    }
}
