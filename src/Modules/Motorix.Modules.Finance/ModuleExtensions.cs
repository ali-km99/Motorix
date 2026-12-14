using Microsoft.Extensions.DependencyInjection;

namespace Motorix.Modules.Finance;

/// <summary>تسجيل وحدة Finance ⭐ (النواة المالية — docs/04 §2).</summary>
public static class ModuleExtensions
{
    /// <summary>تُسجَّل خدمات المحرك المالي هنا (المستندات/الخزائن/اللوتات/القيود — المرحلة 2).</summary>
    public static IServiceCollection AddFinanceModule(this IServiceCollection services) => services;
}
