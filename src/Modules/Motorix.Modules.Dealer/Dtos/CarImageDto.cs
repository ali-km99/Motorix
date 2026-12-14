namespace Motorix.Modules.Dealer.Dtos;

public sealed record CarImageDto(long Id, long CarId, string ImageUrl, bool IsPrimary, int SortOrder);
