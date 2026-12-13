using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Modules.Platform;

/// <summary>تسجيل وحدة Platform (Modular Monolith — 01 §4 «قابلية التوسع»).</summary>
public static class ModuleExtensions
{
    /// <summary>تُسجَّل خدمات الوحدة هنا عند تبنّي ميزاتها (المراحل اللاحقة).</summary>
    public static IServiceCollection AddPlatformModule(this IServiceCollection services) => services;
}
