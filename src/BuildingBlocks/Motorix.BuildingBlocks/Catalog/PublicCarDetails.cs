namespace Motorix.BuildingBlocks.Catalog;

/// <summary>تفاصيل سيارة عامة — الحقول العامة فقط (لا Notes/VIN) + صور وبيانات المعرض للتواصل.</summary>
public sealed record PublicCarDetails
{
    public PublicCarItem Car { get; init; } = new();

    public string? InteriorColor { get; init; }

    public int? NumberOfSeats { get; init; }

    public string? Specs { get; init; }

    public decimal? EngineSize { get; init; }

    public string? BodyCondition { get; init; }

    public IReadOnlyList<string> Images { get; init; } = [];

    public string? ShowroomPhone { get; init; }

    public string? ShowroomEmail { get; init; }

    public string? ShowroomLogoUrl { get; init; }

    public string? ShowroomCoverUrl { get; init; }

    public string? ShowroomWorkingHours { get; init; }

    public string? ShowroomAddress { get; init; }
}
