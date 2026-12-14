using Motorix.Modules.Dealer.Entities;

namespace Motorix.Modules.Dealer.Dtos;

/// <summary>إعلان سيارة (عرض) — لا يعكس أبداً أي حقل تكلفة (التكلفة في Finance فقط — OD-4).</summary>
public sealed record CarDto(
    long Id,
    long StatusId,
    string Brand,
    string Model,
    int Year,
    string? ExteriorColor,
    string? InteriorColor,
    decimal? SellingPrice,
    string? ListingCurrencyCode,
    string? VinNumber,
    int? NumberOfSeats,
    string? Transmission,
    string? FuelType,
    string? Specs,
    decimal? EngineSize,
    string? BodyType,
    string? BodyCondition,
    decimal? Mileage,
    string? MileageUnit,
    string? Condition,
    bool HasLicense,
    bool HasInsurance,
    bool HasCustomsClearance,
    string? PaymentMethod,
    int ListingStatus,
    string Slug,
    DateTime? PublishedAt)
{
    public static CarDto From(Entities.Cars car) =>
        new(
            car.Id,
            car.StatusId,
            car.Brand,
            car.Model,
            car.Year,
            car.ExteriorColor,
            car.InteriorColor,
            car.SellingPrice,
            car.ListingCurrencyCode,
            car.VinNumber,
            car.NumberOfSeats,
            car.Transmission,
            car.FuelType,
            car.Specs,
            car.EngineSize,
            car.BodyType,
            car.BodyCondition,
            car.Mileage,
            car.MileageUnit,
            car.Condition,
            car.HasLicense,
            car.HasInsurance,
            car.HasCustomsClearance,
            car.PaymentMethod,
            car.ListingStatus,
            car.Slug,
            car.PublishedAt);
}
