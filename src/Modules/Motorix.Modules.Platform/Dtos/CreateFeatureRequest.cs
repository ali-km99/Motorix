namespace Motorix.Modules.Platform.Dtos;

/// <summary>إضافة ميزة اشتراك إلى الجدول الديناميكي.</summary>
public sealed record CreateFeatureRequest(string Code, string Name, int Type);
