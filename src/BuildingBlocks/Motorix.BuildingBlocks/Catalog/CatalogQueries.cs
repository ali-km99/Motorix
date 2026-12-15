namespace Motorix.BuildingBlocks.Catalog;

/// <summary>مرشحات البحث المتقدم عن السيارات (docs/01 §3.4 — ماركة/موديل/سنة/سعر/مدينة/وقود/ناقل/هيكل).</summary>
public sealed record CarFilterSpec
{
    /// <summary>نص حر — يُطابَق بعد التطبيع العربي على ماركة+موديل+سنة.</summary>
    public string? Q { get; init; }

    public string? Brand { get; init; }

    public string? Model { get; init; }

    public int? YearFrom { get; init; }

    public int? YearTo { get; init; }

    public decimal? PriceFrom { get; init; }

    public decimal? PriceTo { get; init; }

    /// <summary>مدينة المعرض — تُطبَّق عند التركيب مع IShowroomReadModel.</summary>
    public string? City { get; init; }

    public string? Fuel { get; init; }

    public string? Transmission { get; init; }

    public string? BodyType { get; init; }
}

/// <summary>مرشحات دليل المعارض (مدينة/توثيق/نص).</summary>
public sealed record ShowroomFilterSpec
{
    public string? City { get; init; }

    public bool? Verified { get; init; }

    public string? Q { get; init; }
}
