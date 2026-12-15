namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>صفحة المشاركة العامة — سيارة مُعقَّمة + نموذج التواصل.</summary>
public sealed record SharePageDto(
    string SharePath,
    string? ContactAddress,
    Motorix.BuildingBlocks.Catalog.PublicCarDetails Car);
