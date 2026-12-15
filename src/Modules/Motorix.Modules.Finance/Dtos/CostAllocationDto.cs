namespace Motorix.Modules.Finance.Dtos;

public sealed record CostAllocationDto(
    long Id,
    long CarId,
    decimal OriginalAmount,
    decimal FunctionalAmount,
    int Method,
    decimal? RatioValue,
    string? Notes);
