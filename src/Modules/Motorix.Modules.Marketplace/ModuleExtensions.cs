using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Modules.Marketplace;

/// <summary>تسجيل وحدة Marketplace (Modular Monolith — 01 §4 «قابلية التوسع»).</summary>
public static class ModuleExtensions
{
    /// <summary>تُسجَّل خدمات الوحدة هنا عند تبنّي ميزاتها (المراحل اللاحقة).</summary>
    public static IServiceCollection AddMarketplaceModule(this IServiceCollection services) => services;
}
