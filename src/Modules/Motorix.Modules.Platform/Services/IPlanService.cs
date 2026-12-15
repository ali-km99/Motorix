using Motorix.Modules.Platform.Dtos;

namespace Motorix.Modules.Platform.Services;

/// <summary>إدارة الخطط والجدول الديناميكي للميزات (docs/01 §3.6) — لمنصة الإدارة.</summary>
public interface IPlanService
{
    Task<IReadOnlyList<PlanDto>> ListPlansAsync(CancellationToken ct);

    Task<PlanDto> CreatePlanAsync(CreatePlanRequest request, CancellationToken ct);

    Task<IReadOnlyList<FeatureDto>> ListFeaturesAsync(CancellationToken ct);

    Task<FeatureDto> CreateFeatureAsync(CreateFeatureRequest request, CancellationToken ct);

    /// <summary>شبكة ميزات الخطة الحالية.</summary>
    Task<IReadOnlyList<PlanFeatureValueDto>> GetPlanFeaturesAsync(long planId, CancellationToken ct);

    /// <summary>ضبط شبكة الميزات بالكامل (يحل محل القيم السابقة) — -1 = غير محدود.</summary>
    Task<IReadOnlyList<PlanFeatureValueDto>> SetPlanFeaturesAsync(long planId, SetPlanFeaturesRequest request, CancellationToken ct);
}
