using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Modules.Treasury;

/// <summary>تسجيل وحدة Treasury (Modular Monolith — 01 §4 «قابلية التوسع»).</summary>
public static class ModuleExtensions
{
    /// <summary>تُسجَّل خدمات الوحدة هنا عند تبنّي ميزاتها (المراحل اللاحقة).</summary>
    public static IServiceCollection AddTreasuryModule(this IServiceCollection services) => services;
}
