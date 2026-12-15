namespace Motorix.Modules.Platform.Dtos;

/// <summary>ميزة اشتراك (0 أيقونة منطقية / 1 حد عددي — القيمة -1 غير محدودة).</summary>
public sealed record FeatureDto(long Id, string Code, string Name, int Type);
