namespace Motorix.BuildingBlocks.Catalog;

/// <summary>صف معرض عام في الدليل — بيانات عامة فقط.</summary>
public sealed record PublicShowroomItem
{
    public long TenantId { get; init; }

    public string Slug { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? City { get; init; }

    public string? LogoUrl { get; init; }

    public decimal AverageRating { get; init; }

    public int ReviewCount { get; init; }

    public bool Verified { get; init; }
}
