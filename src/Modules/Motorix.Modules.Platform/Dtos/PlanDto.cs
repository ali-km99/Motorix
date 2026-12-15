namespace Motorix.Modules.Platform.Dtos;

/// <summary>خطة اشتراك.</summary>
public sealed record PlanDto(long Id, string Code, string Name, bool IsActive);
