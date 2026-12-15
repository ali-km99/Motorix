namespace Motorix.BuildingBlocks.Catalog;

/// <summary>مرشحات دليل المعارض (مدينة/توثيق/نص).</summary>
public sealed record ShowroomFilterSpec
{
    public string? City { get; init; }

    public bool? Verified { get; init; }

    public string? Q { get; init; }
}
