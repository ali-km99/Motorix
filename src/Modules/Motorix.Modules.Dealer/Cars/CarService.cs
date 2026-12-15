using System.Text;
using System.Text.RegularExpressions;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Dealer.Dtos;
using Motorix.Modules.Dealer.Entities;

namespace Motorix.Modules.Dealer.Cars;

/// <summary>
/// دورة إعلان السيارة (المرحلة 3): مسودة → منشور → متوقف/مباع → مؤرشف.
/// لا حقل تكلفة هنا إطلاقاً (OD-4 — التكلفة في Finance/สามารVehicleCostComponents)؛
/// VIN فريد لكل معرض؛ الصور تحترم ملكية السيارة (B12).
/// </summary>
public sealed class CarService : ICarService
{
    /// <summary>النمط المعتمد (قرار 3 — ملحق 9): 17 خانة A-Z0-9 مع استبعاد I/O/Q (ISO 3779).</summary>
    private static readonly Regex VinPattern = new("^[A-HJ-NPR-Z0-9]{17}$", RegexOptions.Compiled);

    /// <summary>الانتقالات المسموحة لحالة الإعلان (4 مؤرشف = نهائية).</summary>
    private static readonly Dictionary<int, int[]> Transitions = new()
    {
        [0] = new[] { 1, 4 },
        [1] = new[] { 2, 3, 4 },
        [2] = new[] { 1, 3, 4 },
        [3] = new[] { 4 },
    };

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrencyValidator _currencies;
    private readonly Motorix.BuildingBlocks.Subscriptions.ISubscriptionGuard _subscriptions;

    public CarService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrencyValidator currencies,
        Motorix.BuildingBlocks.Subscriptions.ISubscriptionGuard subscriptions)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currencies = currencies;
        _subscriptions = subscriptions;
    }

    public async Task<CarDto> CreateAsync(CreateCarRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();

        // حد الخطة: MaxCars (docs/01 §3.6 — 403 عند التجاوز)
        _subscriptions.EnsureWithinLimit(
            tenantId,
            "MaxCars",
            _db.Set<Entities.Cars>().Count(c => c.TenantId == tenantId && !c.IsDeleted));
        ValidateListingFields(
            request.Brand,
            request.Model,
            request.Year,
            request.StatusId,
            request.SellingPrice,
            request.ListingCurrencyCode,
            request.VinNumber,
            request.Mileage,
            request.EngineSize,
            null);

        var car = new Entities.Cars
        {
            TenantId = tenantId,
            StatusId = request.StatusId,
            Brand = request.Brand,
            Model = request.Model,
            Year = request.Year,
            ExteriorColor = request.ExteriorColor ?? string.Empty,
            InteriorColor = request.InteriorColor,
            SellingPrice = RoundNullable(request.SellingPrice),
            ListingCurrencyCode = NormalizeCurrency(request.ListingCurrencyCode),
            VinNumber = NormalizeVin(request.VinNumber),
            NumberOfSeats = request.NumberOfSeats,
            Transmission = request.Transmission,
            FuelType = request.FuelType,
            Specs = request.Specs,
            EngineSize = request.EngineSize,
            BodyType = request.BodyType,
            BodyCondition = request.BodyCondition,
            Mileage = request.Mileage,
            MileageUnit = request.MileageUnit,
            Condition = request.Condition,
            HasLicense = request.HasLicense,
            HasInsurance = request.HasInsurance,
            HasCustomsClearance = request.HasCustomsClearance,
            PaymentMethod = request.PaymentMethod,
            ListingStatus = 0,
            Slug = string.Empty,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow,
        };
        car.Slug = BuildUniqueSlug(car.Brand, car.Model, car.Year);
        _db.Add(car);
        await _db.SaveChangesAsync(cancellationToken);
        return CarDto.From(car);
    }

    public async Task<CarDto> UpdateAsync(long carId, UpdateCarRequest request, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        ValidateListingFields(
            request.Brand ?? car.Brand,
            request.Model ?? car.Model,
            request.Year ?? car.Year,
            request.StatusId ?? car.StatusId,
            request.SellingPrice,
            request.ListingCurrencyCode,
            request.VinNumber,
            request.Mileage,
            request.EngineSize,
            carId);

        if (request.Brand is not null)
        {
            car.Brand = request.Brand;
        }

        if (request.Model is not null)
        {
            car.Model = request.Model;
        }

        if (request.Year.HasValue)
        {
            car.Year = request.Year.Value;
        }

        if (request.StatusId.HasValue)
        {
            car.StatusId = request.StatusId.Value;
        }

        if (request.ExteriorColor is not null)
        {
            car.ExteriorColor = request.ExteriorColor;
        }

        if (request.InteriorColor is not null)
        {
            car.InteriorColor = request.InteriorColor;
        }

        if (request.SellingPrice.HasValue)
        {
            car.SellingPrice = RoundNullable(request.SellingPrice);
        }

        if (request.ListingCurrencyCode is not null)
        {
            car.ListingCurrencyCode = NormalizeCurrency(request.ListingCurrencyCode);
        }

        if (request.VinNumber is not null)
        {
            car.VinNumber = NormalizeVin(request.VinNumber);
        }

        if (request.NumberOfSeats.HasValue)
        {
            car.NumberOfSeats = request.NumberOfSeats;
        }

        if (request.Transmission is not null)
        {
            car.Transmission = request.Transmission;
        }

        if (request.FuelType is not null)
        {
            car.FuelType = request.FuelType;
        }

        if (request.Specs is not null)
        {
            car.Specs = request.Specs;
        }

        if (request.EngineSize.HasValue)
        {
            car.EngineSize = request.EngineSize;
        }

        if (request.BodyType is not null)
        {
            car.BodyType = request.BodyType;
        }

        if (request.BodyCondition is not null)
        {
            car.BodyCondition = request.BodyCondition;
        }

        if (request.Mileage.HasValue)
        {
            car.Mileage = request.Mileage;
        }

        if (request.MileageUnit is not null)
        {
            car.MileageUnit = request.MileageUnit;
        }

        if (request.Condition is not null)
        {
            car.Condition = request.Condition;
        }

        if (request.HasLicense.HasValue)
        {
            car.HasLicense = request.HasLicense.Value;
        }

        if (request.HasInsurance.HasValue)
        {
            car.HasInsurance = request.HasInsurance.Value;
        }

        if (request.HasCustomsClearance.HasValue)
        {
            car.HasCustomsClearance = request.HasCustomsClearance.Value;
        }

        if (request.PaymentMethod is not null)
        {
            car.PaymentMethod = request.PaymentMethod;
        }

        car.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return CarDto.From(car);
    }

    public async Task<CarDto> GetAsync(long carId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return CarDto.From(RequireCar(carId));
    }

    public async Task<PagedResult<CarDto>> ListAsync(int page, int pageSize, string? search, int? listingStatus, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        ValidatePaging(page, pageSize);
        var query = _db.Set<Entities.Cars>().Where(c => !c.IsDeleted);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Brand.Contains(term) || c.Model.Contains(term) || (c.VinNumber != null && c.VinNumber.Contains(term)) || c.Slug.Contains(term));
        }

        if (listingStatus.HasValue)
        {
            query = query.Where(c => c.ListingStatus == listingStatus.Value);
        }

        var total = query.Count();
        var items = query
            .OrderByDescending(c => c.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList()
            .Select(CarDto.From)
            .ToList();
        return new PagedResult<CarDto>(items, page, pageSize, total);
    }

    public async Task<CarDto> ChangeStatusAsync(long carId, StatusChangeRequest request, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        if (!Transitions.TryGetValue(car.ListingStatus, out var allowed) || !allowed.Contains(request.ListingStatus))
        {
            throw new AppValidationException($"invalid listing transition: {car.ListingStatus} → {request.ListingStatus}");
        }

        // ميزة الخطة: MarketplaceListing عند النشر (docs/01 §3.6 — 403 عند التجاوز)
        if (request.ListingStatus == 1)
        {
            _subscriptions.EnsureFeature(car.TenantId, "MarketplaceListing");
        }

        car.ListingStatus = request.ListingStatus;
        if (request.ListingStatus == 1 && car.PublishedAt is null)
        {
            car.PublishedAt = _clock.UtcNow;
        }

        car.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return CarDto.From(car);
    }

    public async Task DeleteAsync(long carId, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        car.IsDeleted = true;
        car.DeletedAt = _clock.UtcNow;
        car.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CarImageDto> AddImageAsync(long carId, AddImageRequest request, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        if (string.IsNullOrWhiteSpace(request.ImageUrl))
        {
            throw new AppValidationException("image url is required");
        }

        // حد الخطة: MaxImagesPerCar (docs/01 §3.6 — 403 عند التجاوز)
        _subscriptions.EnsureWithinLimit(
            car.TenantId,
            "MaxImagesPerCar",
            _db.Set<CarImages>().Count(i => i.CarId == car.Id));

        var nextOrder = _db.Set<CarImages>().Where(i => i.CarId == car.Id).Select(i => (int?)i.SortOrder).Max() + 1 ?? 0;
        var image = new CarImages
        {
            CarId = car.Id,
            ImageUrl = request.ImageUrl,
            IsPrimary = request.IsPrimary ?? false,
            SortOrder = request.SortOrder ?? nextOrder,
            CreatedAt = _clock.UtcNow,
        };
        _db.Add(image);
        if (image.IsPrimary)
        {
            ClearPrimaryExcept(car.Id, null);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new CarImageDto(image.Id, image.CarId, image.ImageUrl, image.IsPrimary, image.SortOrder);
    }

    public async Task SetPrimaryImageAsync(long carId, long imageId, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        var image = RequireImage(car, imageId);
        ClearPrimaryExcept(car.Id, image.Id);
        image.IsPrimary = true;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveImageAsync(long carId, long imageId, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        var image = RequireImage(car, imageId);
        _db.Remove(image);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<FeatureDto> CreateFeatureAsync(CreateFeatureRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Category))
        {
            throw new AppValidationException("feature name and category are required");
        }

        if (_db.Set<Features>().Any(f => f.Name == request.Name))
        {
            throw new ConflictException("feature already exists in this showroom");
        }

        var feature = new Features { TenantId = tenantId, Name = request.Name, Category = request.Category };
        _db.Add(feature);
        await _db.SaveChangesAsync(cancellationToken);
        return new FeatureDto(feature.Id, feature.Name, feature.Category);
    }

    public async Task<FeatureDto> UpdateFeatureAsync(long featureId, CreateFeatureRequest request, CancellationToken cancellationToken = default)
    {
        var feature = RequireFeature(featureId);
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Category))
        {
            throw new AppValidationException("feature name and category are required");
        }

        if (_db.Set<Features>().Any(f => f.Name == request.Name && f.Id != feature.Id))
        {
            throw new ConflictException("feature already exists in this showroom");
        }

        feature.Name = request.Name;
        feature.Category = request.Category;
        await _db.SaveChangesAsync(cancellationToken);
        return new FeatureDto(feature.Id, feature.Name, feature.Category);
    }

    public async Task DeleteFeatureAsync(long featureId, CancellationToken cancellationToken = default)
    {
        var feature = RequireFeature(featureId);
        var assignments = _db.Set<CarFeatureAssignments>().Where(a => a.FeatureId == feature.Id).ToList();
        foreach (var assignment in assignments)
        {
            _db.Remove(assignment);
        }

        _db.Remove(feature);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FeatureDto>> ListFeaturesAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return _db.Set<Features>().OrderBy(f => f.Name).ToList().Select(f => new FeatureDto(f.Id, f.Name, f.Category)).ToList();
    }

    public async Task AssignFeatureAsync(long carId, long featureId, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        var feature = _db.Set<Features>().FirstOrDefault(f => f.Id == featureId)
            ?? throw new NotFoundException("feature not found");
        if (_db.Set<CarFeatureAssignments>().Any(a => a.CarId == car.Id && a.FeatureId == feature.Id))
        {
            throw new ConflictException("feature already assigned");
        }

        _db.Add(new CarFeatureAssignments { CarId = car.Id, FeatureId = feature.Id });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnassignFeatureAsync(long carId, long featureId, CancellationToken cancellationToken = default)
    {
        var car = RequireCar(carId);
        var assignment = _db.Set<CarFeatureAssignments>().FirstOrDefault(a => a.CarId == car.Id && a.FeatureId == featureId)
            ?? throw new NotFoundException("feature not assigned");
        _db.Remove(assignment);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private void ValidateListingFields(
        string brand,
        string model,
        int year,
        long statusId,
        decimal? sellingPrice,
        string? currencyCode,
        string? vin,
        decimal? mileage,
        decimal? engineSize,
        long? carId)
    {
        if (string.IsNullOrWhiteSpace(brand) || string.IsNullOrWhiteSpace(model))
        {
            throw new AppValidationException("brand and model are required");
        }

        var maxYear = _clock.UtcNow.Year + 1;
        if (year < 1900 || year > maxYear)
        {
            throw new AppValidationException("year out of range");
        }

        if (!_db.Set<CarStatuses>().Any(s => s.Id == statusId))
        {
            throw new AppValidationException("unknown car status");
        }

        if (sellingPrice.HasValue)
        {
            if (sellingPrice.Value < 0)
            {
                throw new AppValidationException("selling price cannot be negative");
            }

            if (!FinancialPrecision.HasScale(sellingPrice.Value, FinancialPrecision.AmountScale))
            {
                throw new AppValidationException("selling price exceeds 4 decimal places");
            }
        }

        if (currencyCode is not null && !_currencies.IsSupported(currencyCode))
        {
            throw new AppValidationException("unsupported currency: " + currencyCode);
        }

        if (mileage.HasValue && mileage.Value < 0)
        {
            throw new AppValidationException("mileage cannot be negative");
        }

        if (engineSize.HasValue && engineSize.Value < 0)
        {
            throw new AppValidationException("engine size cannot be negative");
        }

        var normalizedVin = NormalizeVin(vin);
        if (normalizedVin is not null)
        {
            // قرار VIN المعتمد (قرار 3 — ملحق 9): 17 خانة A-Z0-9 بلا I/O/Q؛ فريد داخل المعرض وغير حساس لحالة الأحرف
            if (!VinPattern.IsMatch(normalizedVin))
            {
                throw new AppValidationException("VIN must be 17 chars of A-Z0-9 excluding I/O/Q (approved VIN rules — ملحق 9)");
            }

            var clash = _db.Set<Entities.Cars>().Any(c => c.VinNumber == normalizedVin && (!carId.HasValue || c.Id != carId.Value));
            if (clash)
            {
                throw new ConflictException("VIN already registered in this showroom");
            }
        }
    }

    private static string? NormalizeVin(string? vin) =>
        string.IsNullOrWhiteSpace(vin) ? null : vin.Trim().ToUpperInvariant();

    private static string? NormalizeCurrency(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();

    private static decimal? RoundNullable(decimal? value) =>
        value.HasValue ? FinancialPrecision.RoundAmount(value.Value) : null;

    private static void ValidatePaging(int page, int pageSize)
    {
        if (page < 1)
        {
            throw new AppValidationException("page must be >= 1");
        }

        if (pageSize < 1 || pageSize > 50)
        {
            throw new AppValidationException("pageSize must be between 1 and 50 (B13)");
        }
    }

    private string BuildUniqueSlug(string brand, string model, int year)
    {
        var baseSlug = Slugify($"{brand}-{model}-{year}");
        var candidate = baseSlug;
        var suffix = 2;
        while (_db.Set<Entities.Cars>().Any(c => c.Slug == candidate))
        {
            candidate = baseSlug + "-" + suffix++;
        }

        return candidate;
    }

    private static string Slugify(string value)
    {
        var ascii = new StringBuilder();
        foreach (var ch in value.ToLowerInvariant())
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
            {
                ascii.Append(ch);
            }
            else
            {
                ascii.Append('-');
            }
        }

        var slug = Regex.Replace(ascii.ToString(), "-+", "-").Trim('-');
        return slug.Length == 0 ? "car" : slug;
    }

    private void ClearPrimaryExcept(long carId, long? keepImageId)
    {
        var primaries = _db.Set<CarImages>()
            .Where(i => i.CarId == carId && i.IsPrimary && (!keepImageId.HasValue || i.Id != keepImageId.Value))
            .ToList();
        foreach (var primary in primaries)
        {
            primary.IsPrimary = false;
        }
    }

    private Features RequireFeature(long featureId) =>
        _db.Set<Features>().FirstOrDefault(f => f.Id == featureId)
            ?? throw new NotFoundException("feature not found");

    private Entities.Cars RequireCar(long carId) =>
        _db.Set<Entities.Cars>().FirstOrDefault(c => c.Id == carId && !c.IsDeleted)
            ?? throw new NotFoundException("car not found");

    /// <summary>B12: الصورة يجب أن تنتمي للسيارة المذكورة في المسار (وبنفس المستأجر عبر الفلاتر).</summary>
    private CarImages RequireImage(Entities.Cars car, long imageId) =>
        _db.Set<CarImages>().FirstOrDefault(i => i.Id == imageId && i.CarId == car.Id)
            ?? throw new NotFoundException("image not found for this car");
}
