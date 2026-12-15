namespace Motorix.BuildingBlocks.Catalog;

/// <summary>صفحة معرض عامة — وسائط وتواصل ووصف (لا شيء من بيانات الاشتراك أو المالية).</summary>
public sealed record PublicShowroomDetails
{
    public PublicShowroomItem Showroom { get; init; } = new();

    public string? CoverUrl { get; init; }

    public string? Description { get; init; }

    public string? Phone { get; init; }

    public string? Email { get; init; }

    public string? Address { get; init; }

    public string? WorkingHours { get; init; }

    public string? SocialLinksJson { get; init; }

    public decimal? Latitude { get; init; }

    public decimal? Longitude { get; init; }
}
