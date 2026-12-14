namespace Motorix.Modules.Dealer.Dtos;

/// <summary>تعديل إعلان — الحقول المُرسلة فقط تتغير (الـ Slug لا يتغير).</summary>
public sealed record UpdateCarRequest(
    string? Brand,
    string? Model,
    int? Year,
    long? StatusId,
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
    bool? HasLicense,
    bool? HasInsurance,
    bool? HasCustomsClearance,
    string? PaymentMethod);
