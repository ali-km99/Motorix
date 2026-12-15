namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>رابط مشاركة — المسار يُولَّد من ShareLinks فقط (إصلاح B5).</summary>
public sealed record ShareDto(
    long Id,
    long CarId,
    string Token,
    string Path,
    string? ContactAddress,
    DateTime? ExpiresAt,
    bool IsActive,
    int ViewsCount,
    DateTime CreatedAt);
