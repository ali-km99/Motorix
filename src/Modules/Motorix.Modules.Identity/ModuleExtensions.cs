using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Modules.Identity;

/// <summary>تسجيل وحدة Identity (Modular Monolith — 01 §4 «قابلية التوسع»).</summary>
public static class ModuleExtensions
{
    /// <summary>تُسجَّل خدمات الوحدة هنا عند تبنّي ميزاتها (المراحل اللاحقة).</summary>
    public static IServiceCollection AddIdentityModule(this IServiceCollection services) => services;
}
