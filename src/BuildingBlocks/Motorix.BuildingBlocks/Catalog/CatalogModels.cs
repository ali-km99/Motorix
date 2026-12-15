namespace Motorix.BuildingBlocks.Catalog;

/// <summary>
/// صف سيارة عام للسوق — مُعقَّم بالبناء: لا تكلفة/ربح/VIN/ملاحظات إطلاقاً (docs/01 §3.4).
/// حقول المعرض تُملأ عند التركيب من IShowroomReadModel.
/// </summary>
public sealed record PublicCarItem
{
    public string Slug { get; init; } = string.Empty;

    public string Brand { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public int Year { get; init; }

    public string? ExteriorColor { get; init; }

    public decimal? SellingPrice { get; init; }

    public string? ListingCurrencyCode { get; init; }

    public string? Transmission { get; init; }

    public string? FuelType { get; init; }

    public string? BodyType { get; init; }

    public decimal? Mileage { get; init; }

    public string? MileageUnit { get; init; }

    public string? Condition { get; init; }

    public bool HasLicense { get; init; }

    public bool HasInsurance { get; init; }

    public bool HasCustomsClearance { get; init; }

    public string? PaymentMethod { get; init; }

    public string? ImageUrl { get; init; }

    public DateTime? PublishedAt { get; init; }

    public long ViewsCount { get; init; }

    /// <summary>معرف المستأجر للدمج الداخلي — ليس حقلًا حساسًا.</summary>
    public long TenantId { get; init; }

    public string? ShowroomName { get; init; }

    public string? ShowroomSlug { get; init; }

    public bool ShowroomVerified { get; init; }

    public string? ShowroomCity { get; init; }
}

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
