using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Text;
using Motorix.Modules.Dealer.Entities;

namespace Motorix.Modules.Dealer.Services;

/// <summary>
/// قراءة السيارات للسوق العام: منشور فقط + تطبيع عربي + متجاوزةً فلاتر المستأجر (docs/04 §3).
/// التعقيم بالبناء: لا تُقرأ Notes/VinNumber ولا أي حقل تكلفة إطلاقاً (OD-4 / docs/01 §3.4).
/// </summary>
public sealed class PublicCarCatalog(IAppDbContext db) : ICarReadModel
{
    public async Task<IReadOnlyList<PublicCarItem>> ListPublishedAsync(CarFilterSpec filter, CancellationToken ct)
    {
        var query = db.Set<Cars>()
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.ListingStatus == 1);

        if (filter.YearFrom is not null)
        {
            query = query.Where(c => c.Year >= filter.YearFrom);
        }

        if (filter.YearTo is not null)
        {
            query = query.Where(c => c.Year <= filter.YearTo);
        }

        if (filter.PriceFrom is not null)
        {
            query = query.Where(c => c.SellingPrice != null && c.SellingPrice >= filter.PriceFrom);
        }

        if (filter.PriceTo is not null)
        {
            query = query.Where(c => c.SellingPrice != null && c.SellingPrice <= filter.PriceTo);
        }

        var rows = await query.ToListAsync(ct);
        rows = FilterText(rows, filter);
        return await MapAsync(rows, ct);
    }

    public async Task<PublicCarDetails?> GetPublishedBySlugAsync(string slug, CancellationToken ct)
    {
        var key = slug.Trim().ToLowerInvariant();
        var car = await db.Set<Cars>()
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => !c.IsDeleted && c.ListingStatus == 1 && c.Slug == key, ct);
        if (car is null)
        {
            return null;
        }

        var images = await db.Set<CarImages>()
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.CarId == car.Id)
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .Select(i => i.ImageUrl)
            .ToListAsync(ct);

        return new PublicCarDetails
        {
            Car = MapItem(car, images.FirstOrDefault()),
            InteriorColor = car.InteriorColor,
            NumberOfSeats = car.NumberOfSeats,
            Specs = car.Specs,
            EngineSize = car.EngineSize,
            BodyCondition = car.BodyCondition,
            Images = images,
        };
    }

    public async Task<bool> TryIncrementViewsAsync(string slug, CancellationToken ct)
    {
        var key = slug.Trim().ToLowerInvariant();
        var car = await db.Set<Cars>()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => !c.IsDeleted && c.ListingStatus == 1 && c.Slug == key, ct);
        if (car is null)
        {
            return false;
        }

        car.MarketplaceViewsCount += 1;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>مرشحات نصية بعد التطبيع العربي (خارج شجرة الاستعلام).</summary>
    private static List<Cars> FilterText(List<Cars> rows, CarFilterSpec filter)
    {
        var result = rows;

        if (!string.IsNullOrWhiteSpace(filter.Brand))
        {
            var brand = ArabicTextNormalizer.Normalize(filter.Brand);
            result = result.Where(c => ArabicTextNormalizer.Normalize(c.Brand).Contains(brand)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.Model))
        {
            var model = ArabicTextNormalizer.Normalize(filter.Model);
            result = result.Where(c => ArabicTextNormalizer.Normalize(c.Model).Contains(model)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.Fuel))
        {
            var fuel = ArabicTextNormalizer.Normalize(filter.Fuel);
            result = result.Where(c => ArabicTextNormalizer.Normalize(c.FuelType).Contains(fuel)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.Transmission))
        {
            var transmission = ArabicTextNormalizer.Normalize(filter.Transmission);
            result = result.Where(c => ArabicTextNormalizer.Normalize(c.Transmission).Contains(transmission)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.BodyType))
        {
            var body = ArabicTextNormalizer.Normalize(filter.BodyType);
            result = result.Where(c => ArabicTextNormalizer.Normalize(c.BodyType).Contains(body)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = ArabicTextNormalizer.Normalize(filter.Q);
            result = result
                .Where(c => (ArabicTextNormalizer.Normalize(c.Brand) + " " + ArabicTextNormalizer.Normalize(c.Model) + " " + c.Year).Contains(q))
                .ToList();
        }

        return result;
    }

    private async Task<IReadOnlyList<PublicCarItem>> MapAsync(List<Cars> rows, CancellationToken ct)
    {
        var ids = rows.Select(c => c.Id).ToList();
        var primary = new Dictionary<long, string?>();
        if (ids.Count > 0)
        {
            var images = await db.Set<CarImages>()
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(i => ids.Contains(i.CarId))
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.SortOrder)
                .ThenBy(i => i.Id)
                .ToListAsync(ct);
            foreach (var image in images)
            {
                primary.TryAdd(image.CarId, image.ImageUrl);
            }
        }

        return rows.Select(c => MapItem(c, primary.TryGetValue(c.Id, out var url) ? url : null)).ToList();
    }

    /// <summary>التعقيم بالبناء: ينقل الحقول العامة فقط — لا Notes ولا VinNumber.</summary>
    private static PublicCarItem MapItem(Cars car, string? imageUrl) => new()
    {
        Slug = car.Slug,
        Brand = car.Brand,
        Model = car.Model,
        Year = car.Year,
        ExteriorColor = car.ExteriorColor,
        SellingPrice = car.SellingPrice,
        ListingCurrencyCode = car.ListingCurrencyCode,
        Transmission = car.Transmission,
        FuelType = car.FuelType,
        BodyType = car.BodyType,
        Mileage = car.Mileage,
        MileageUnit = car.MileageUnit,
        Condition = car.Condition,
        HasLicense = car.HasLicense,
        HasInsurance = car.HasInsurance,
        HasCustomsClearance = car.HasCustomsClearance,
        PaymentMethod = car.PaymentMethod,
        ImageUrl = imageUrl,
        PublishedAt = car.PublishedAt,
        ViewsCount = car.MarketplaceViewsCount,
        TenantId = car.TenantId,
    };
}
