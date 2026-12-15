namespace Motorix.Modules.Platform.Dtos;

/// <summary>عدد الاشتراكات النشطة لكل خطة (لوحة المؤشرات).</summary>
public sealed record PlanCountDto(string PlanCode, string PlanName, int Count);
