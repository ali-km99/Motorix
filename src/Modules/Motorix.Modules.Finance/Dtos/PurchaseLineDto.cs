namespace Motorix.Modules.Finance.Dtos;

public sealed record PurchaseLineDto(
    long Id,
    long CarId,
    string? Description,
    decimal OriginalAmount,
    decimal RecognitionRate,
    decimal FunctionalAmount);
