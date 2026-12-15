using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Text;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// السوق العام (المرحلة 10): يركّب قراءتَي السيارات (Dealer) والمعارض (Identity) عبر العقود،
/// يطبّق التطبيع العربي والفرز والترقيم (PageSize 1–50)، ويستبعد المعارض غير النشطة.
/// الاستجابات مُعقَّمة بالبناء — لا تكلفة/ربح/VIN/ملاحظات (docs/01 §3.4).
/// </summary>
public sealed class PublicMarketplaceService(
    ICarReadModel cars,
    IShowroomReadModel showrooms,
    Motorix.BuildingBlocks.Subscriptions.ISubscriptionGuard subscriptions)
    : IPublicMarketplaceService
{
    public async Task<PagedResult<PublicCarItem>> SearchAsync(
        CarFilterSpec filter,
        string? sort,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var rows = await cars.ListPublishedAsync(filter, ct);
        var items = await FillShowroomsAsync(rows, ct);

        if (!string.IsNullOrWhiteSpace(filter.City))
        {
            var city = ArabicTextNormalizer.Normalize(filter.City);
            items = items
                .Where(i => ArabicTextNormalizer.Normalize(i.ShowroomCity).Contains(city))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.Showroom))
        {
            var slug = filter.Showroom.Trim();
            items = items
                .Where(i => string.Equals(i.ShowroomSlug, slug, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var sorted = Sort(items, sort);
        return Page(sorted, page, pageSize);
    }

    public async Task<PublicCarDetails?> GetCarAsync(string slug, CancellationToken ct)
    {
        var details = await cars.GetPublishedBySlugAsync(slug, ct);
        if (details is null)
        {
            return null;
        }

        var showroom = await showrooms.GetActiveByIdAsync(details.Car.TenantId, ct);
        if (showroom is null)
        {
            return null; // معرض غير نشط → السيارة غير مرئية في السوق (docs/04 §3)
        }

        _ = await cars.TryIncrementViewsAsync(slug, ct);

        return details with
        {
            Car = details.Car with
            {
                ViewsCount = details.Car.ViewsCount + 1,
                ShowroomName = showroom.Showroom.Name,
                ShowroomSlug = showroom.Showroom.Slug,
                ShowroomVerified = showroom.Showroom.Verified,
                ShowroomCity = showroom.Showroom.City,
            },
            ShowroomPhone = showroom.Phone,
            ShowroomEmail = showroom.Email,
            ShowroomLogoUrl = showroom.Showroom.LogoUrl,
            ShowroomCoverUrl = showroom.CoverUrl,
            ShowroomWorkingHours = showroom.WorkingHours,
            ShowroomAddress = showroom.Address,
        };
    }

    public async Task<IReadOnlyList<PublicCarItem>> FeaturedAsync(int count, CancellationToken ct)
    {
        var rows = await cars.ListPublishedAsync(new CarFilterSpec(), ct);
        var items = await FillShowroomsAsync(rows, ct);

        // ميزة الخطة: FeaturedListings (docs/01 §3.6) — ثم الموثّق أولاً ثم الأكثر مشاهدة (docs/01 §3.4)
        var allowed = subscriptions.TenantsWithFeature(items.Select(i => i.TenantId).Distinct().ToList(), "FeaturedListings");
        return items
            .Where(i => allowed.Contains(i.TenantId))
            .OrderByDescending(i => i.ShowroomVerified)
            .ThenByDescending(i => i.ViewsCount)
            .ThenByDescending(i => i.PublishedAt ?? DateTime.MinValue)
            .Take(Math.Clamp(count, 1, 50))
            .ToList();
    }

    public async Task<PagedResult<PublicShowroomItem>> ListShowroomsAsync(
        ShowroomFilterSpec filter,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var items = await showrooms.ListActiveAsync(filter, ct);
        return Page(items, page, pageSize);
    }

    public Task<PublicShowroomDetails?> GetShowroomAsync(string slug, CancellationToken ct) =>
        showrooms.GetActiveBySlugAsync(slug, ct);

    /// <summary>يربط صفوف السيارات بمعرضها النشط — المفقود يُستبعد (معرض غير نشط).</summary>
    private async Task<IReadOnlyList<PublicCarItem>> FillShowroomsAsync(
        IReadOnlyList<PublicCarItem> rows,
        CancellationToken ct)
    {
        var ids = rows.Select(r => r.TenantId).Distinct().ToList();
        var map = (await showrooms.GetByIdsAsync(ids, ct)).ToDictionary(s => s.TenantId);

        return rows
            .Where(r => map.ContainsKey(r.TenantId))
            .Select(r => r with
            {
                ShowroomName = map[r.TenantId].Name,
                ShowroomSlug = map[r.TenantId].Slug,
                ShowroomVerified = map[r.TenantId].Verified,
                ShowroomCity = map[r.TenantId].City,
            })
            .ToList();
    }

    /// <summary>فرز متعدد: الأحدث (افتراضي)/سعر صاعد/سعر نازل/سنة/مشاهدات.</summary>
    private static IReadOnlyList<PublicCarItem> Sort(IReadOnlyList<PublicCarItem> items, string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "price_asc" => items.OrderBy(i => i.SellingPrice ?? decimal.MaxValue).ToList(),
            "price_desc" => items.OrderByDescending(i => i.SellingPrice ?? decimal.MinValue).ToList(),
            "year_desc" => items.OrderByDescending(i => i.Year).ToList(),
            "views_desc" => items.OrderByDescending(i => i.ViewsCount).ToList(),
            _ => items.OrderByDescending(i => i.PublishedAt ?? DateTime.MinValue).ToList(),
        };

    /// <summary>ترقيم موحد — PageSize مقيد 1–50 (B13 / docs/01 §3.4).</summary>
    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize)
    {
        var size = Math.Clamp(pageSize, 1, 50);
        var number = Math.Max(1, page);
        var total = items.Count;
        var slice = items.Skip((number - 1) * size).Take(size).ToList();
        return new PagedResult<T>(slice, number, size, total);
    }
}
