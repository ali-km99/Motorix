namespace Motorix.Modules.Platform.Dtos;

/// <summary>ضبط شبكة ميزات الخطة بالكامل (يحل محل القيم السابقة).</summary>
public sealed record SetPlanFeaturesRequest(IReadOnlyList<PlanFeatureValueDto> Features);
