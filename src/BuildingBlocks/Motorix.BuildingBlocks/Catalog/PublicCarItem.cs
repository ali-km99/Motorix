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
