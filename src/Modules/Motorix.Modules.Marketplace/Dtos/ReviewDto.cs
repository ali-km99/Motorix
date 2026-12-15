namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>تقييم عام — بلا هوية المقيّم (تعقيم الخصوصية).</summary>
public sealed record ReviewDto(
    long Id,
    int Rating,
    string? Comment,
    string? DealerReply,
    DateTime? DealerRepliedAt,
    DateTime CreatedAt);
