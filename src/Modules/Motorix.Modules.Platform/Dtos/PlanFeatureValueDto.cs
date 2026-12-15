namespace Motorix.Modules.Platform.Dtos;

/// <summary>قيمة ميزة داخل خطة (BooleanValue للأيقونات، NumericValue للحدود — -1 غير محدود).</summary>
public sealed record PlanFeatureValueDto(string FeatureCode, int Type, bool BooleanValue, int NumericValue);
