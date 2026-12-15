using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// التقييمات: 1–5 نجوم + تعليق + رد المعرض مرة واحدة + متوسط تلقائي (docs/01 §3.5).
/// التقييم يُوجَّه لمعرض آخر — القراءة/الكتابة العامة تتجاوز فلاتر المستأجر (docs/04 §3)؛
/// الرد من داخل المعرض (فلاتر العزل تحميه).
/// </summary>
public sealed class ReviewService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    ITenantContext tenant,
    IShowroomReadModel showrooms) : IReviewService
{
    public async Task<ReviewDto> CreateAsync(string showroomSlug, CreateReviewRequest request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        if (request.Rating is < 1 or > 5)
        {
            throw new AppValidationException("rating must be between 1 and 5");
        }

        var showroom = await showrooms.GetActiveBySlugAsync(showroomSlug, ct);
        if (showroom is null)
        {
            throw new NotFoundException("showroom not found");
        }

        var duplicate = db.SetUnfiltered<Entities.DealerReviews>()
            .Any(r => r.TenantId == showroom.Showroom.TenantId && r.MarketplaceUserId == userId);
        if (duplicate)
        {
            throw new ConflictException("review already exists for this showroom");
        }

        var review = new Entities.DealerReviews
        {
            TenantId = showroom.Showroom.TenantId,
            MarketplaceUserId = userId,
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            IsApproved = true,
            CreatedAt = clock.UtcNow,
        };
        db.Add(review);
        await db.SaveChangesAsync(ct);
        await RecomputeRatingAsync(review.TenantId, ct);
        return Map(review);
    }

    public async Task<PagedResult<ReviewDto>> ListAsync(string showroomSlug, int page, int pageSize, CancellationToken ct)
    {
        var showroom = await showrooms.GetActiveBySlugAsync(showroomSlug, ct);
        if (showroom is null)
        {
            throw new NotFoundException("showroom not found");
        }

        var rows = db.SetUnfiltered<Entities.DealerReviews>()
            .Where(r => r.TenantId == showroom.Showroom.TenantId && r.IsApproved)
            .OrderByDescending(r => r.CreatedAt)
            .ToList();

        var size = Math.Clamp(pageSize, 1, 50);
        var number = Math.Max(1, page);
        var items = rows.Skip((number - 1) * size).Take(size).Select(Map).ToList();
        return new PagedResult<ReviewDto>(items, number, size, rows.Count);
    }

    public async Task<ReviewDto> ReplyAsync(long reviewId, ReplyReviewRequest request, CancellationToken ct)
    {
        _ = tenant.RequireTenant();
        if (string.IsNullOrWhiteSpace(request.Reply))
        {
            throw new AppValidationException("reply is required");
        }

        // فلتر المستأجر يحمي: معرض لا يرد على تقييم معرض آخر
        var review = db.Set<Entities.DealerReviews>().FirstOrDefault(r => r.Id == reviewId);
        if (review is null)
        {
            throw new NotFoundException("review not found");
        }

        if (review.DealerReply is not null)
        {
            throw new ConflictException("review already has a dealer reply");
        }

        review.DealerReply = request.Reply.Trim();
        review.DealerRepliedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Map(review);
    }

    private async Task RecomputeRatingAsync(long tenantId, CancellationToken ct)
    {
        var approved = db.SetUnfiltered<Entities.DealerReviews>()
            .Where(r => r.TenantId == tenantId && r.IsApproved)
            .ToList();
        var count = approved.Count;
        var average = count == 0 ? 0m : decimal.Round(approved.Average(r => (decimal)r.Rating), 2);
        _ = await showrooms.SetRatingsAsync(tenantId, average, count, ct);
    }

    private static ReviewDto Map(Entities.DealerReviews review) => new(
        review.Id,
        review.Rating,
        review.Comment,
        review.DealerReply,
        review.DealerRepliedAt,
        review.CreatedAt);
}
