using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Modules.Dealer;

/// <summary>تسجيل وحدة Dealer (Modular Monolith — 01 §4 «قابلية التوسع»).</summary>
public static class ModuleExtensions
{
    /// <summary>تُسجَّل خدمات الوحدة هنا عند تبنّي ميزاتها (المراحل اللاحقة).</summary>
    public static IServiceCollection AddDealerModule(this IServiceCollection services) => services;
}
