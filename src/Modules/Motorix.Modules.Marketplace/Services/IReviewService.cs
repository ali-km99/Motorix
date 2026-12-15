using Motorix.BuildingBlocks.Api;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>تقييمات المعارض (1–5 نجوم + رد مرة واحدة + متوسط تلقائي) — docs/01 §3.5.</summary>
public interface IReviewService
{
    /// <summary>تقييم واحد لكل مستخدم لكل معرض (409 عند التكرار) — يحدّث متوسط المعرض تلقائياً.</summary>
    Task<ReviewDto> CreateAsync(string showroomSlug, CreateReviewRequest request, CancellationToken ct);

    /// <summary>قائمة التقييمات المعتمدة للعرض العام.</summary>
    Task<PagedResult<ReviewDto>> ListAsync(string showroomSlug, int page, int pageSize, CancellationToken ct);

    /// <summary>رد المعرض على تقييمه — مرة واحدة فقط (409 عند التكرار).</summary>
    Task<ReviewDto> ReplyAsync(long reviewId, ReplyReviewRequest request, CancellationToken ct);
}
