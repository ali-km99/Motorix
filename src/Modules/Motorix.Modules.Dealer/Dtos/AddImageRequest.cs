namespace Motorix.Modules.Dealer.Dtos;

public sealed record AddImageRequest(string ImageUrl, bool? IsPrimary, int? SortOrder);
