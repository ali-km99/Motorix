using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Sharing;
using Motorix.Modules.Marketplace.Dtos;
using Motorix.Modules.Marketplace.Services;

namespace Motorix.Modules.Marketplace.Endpoints;

/// <summary>
/// نقاط نهاية السوق العام (المرحلة 10) — مفتوحة للزوار بلا مصادقة (docs/01 §3.4)،
/// والاستجابات مُعقَّمة: لا تكلفة/ربح/VIN/ملاحظات إطلاقاً.
/// </summary>
public static class MarketplaceEndpoints
{
    public static IEndpointRouteBuilder MapMarketplaceRoutes(this IEndpointRouteBuilder app)
    {
        var market = app.MapGroup("/api/v1/marketplace");

        market.MapGet("cars", async (
            string? q,
            string? brand,
            string? model,
            int? yearFrom,
            int? yearTo,
            decimal? priceFrom,
            decimal? priceTo,
            string? city,
            string? fuel,
            string? transmission,
            string? bodyType,
            string? showroom,
            string? sort,
            int? page,
            int? pageSize,
            IPublicMarketplaceService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<PagedResult<PublicCarItem>>.Ok(
                await service.SearchAsync(
                    new CarFilterSpec
                    {
                        Q = q,
                        Brand = brand,
                        Model = model,
                        YearFrom = yearFrom,
                        YearTo = yearTo,
                        PriceFrom = priceFrom,
                        PriceTo = priceTo,
                        City = city,
                        Fuel = fuel,
                        Transmission = transmission,
                        BodyType = bodyType,
                        Showroom = showroom,
                    },
                    sort,
                    page ?? 1,
                    pageSize ?? 20,
                    ct),
                ctx.TraceIdentifier)));

        market.MapGet("cars/{slug}", async (string slug, IPublicMarketplaceService service, HttpContext ctx, CancellationToken ct) =>
        {
            var details = await service.GetCarAsync(slug, ct);
            return details is null
                ? Results.NotFound(ApiResponse<PublicCarDetails>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "car not found",
                    },
                    ctx.TraceIdentifier))
                : Results.Ok(ApiResponse<PublicCarDetails>.Ok(details, ctx.TraceIdentifier));
        });

        market.MapGet("featured", async (int? count, IPublicMarketplaceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<PublicCarItem>>.Ok(
                await service.FeaturedAsync(count ?? 8, ct),
                ctx.TraceIdentifier)));

        market.MapGet("showrooms", async (
            string? city,
            bool? verified,
            string? q,
            int? page,
            int? pageSize,
            IPublicMarketplaceService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<PagedResult<PublicShowroomItem>>.Ok(
                await service.ListShowroomsAsync(
                    new ShowroomFilterSpec
                    {
                        City = city,
                        Verified = verified,
                        Q = q,
                    },
                    page ?? 1,
                    pageSize ?? 20,
                    ct),
                ctx.TraceIdentifier)));

        market.MapGet("showrooms/{slug}", async (string slug, IPublicMarketplaceService service, HttpContext ctx, CancellationToken ct) =>
        {
            var details = await service.GetShowroomAsync(slug, ct);
            return details is null
                ? Results.NotFound(ApiResponse<PublicShowroomDetails>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "showroom not found",
                    },
                    ctx.TraceIdentifier))
                : Results.Ok(ApiResponse<PublicShowroomDetails>.Ok(details, ctx.TraceIdentifier));
        });

        // ── الثقة والتحليلات (المرحلة 11) ──
        market.MapGet("showrooms/{slug}/reviews", async (string slug, int? page, int? pageSize, IReviewService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PagedResult<ReviewDto>>.Ok(
                await service.ListAsync(slug, page ?? 1, pageSize ?? 20, ct),
                ctx.TraceIdentifier)));

        market.MapPost("showrooms/{slug}/reviews", async (string slug, CreateReviewRequest request, IReviewService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ReviewDto>.Ok(
                await service.CreateAsync(slug, request, ct),
                ctx.TraceIdentifier)))
            .RequireAuthorization();

        market.MapPost("reviews/{id:long}/reply", async (long id, ReplyReviewRequest request, IReviewService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ReviewDto>.Ok(
                await service.ReplyAsync(id, request, ct),
                ctx.TraceIdentifier)))
            .RequireAuthorization()
            .RequireRole("Owner", "Staff");

        market.MapPost("cars/{slug}/events", async (string slug, TrackEventRequest request, IEventService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.TrackAsync(slug, request, ctx.Connection.RemoteIpAddress?.ToString(), ctx.Request.Headers.UserAgent.ToString(), ct);
            return Results.Ok(ApiResponse<object>.Ok(new { recorded = true }, ctx.TraceIdentifier));
        });

        market.MapPost("cars/{slug}/reports", async (string slug, SubmitReportRequest request, IReportService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ReportDto>.Ok(
                await service.SubmitAsync(slug, request, ct),
                ctx.TraceIdentifier)))
            .RequireRateLimiting("reports");

        market.MapGet("shares/{token}", async (string token, IShareService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SharePageDto>.Ok(
                await service.GetPageAsync(token, ctx.Connection.RemoteIpAddress?.ToString(), ctx.Request.Headers.UserAgent.ToString(), ct),
                ctx.TraceIdentifier)))
            .RequireRateLimiting("shares");

        market.MapPost("shares/{token}/contact", async (string token, ContactSubmissionRequest request, IShareService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.SubmitContactAsync(token, request, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { received = true }, ctx.TraceIdentifier));
        })
            .RequireRateLimiting("reports");

        market.MapGet("qr/cars/{slug}", (string slug, string? format, IQrCodeService qr, MarketplacePublicOptions options, HttpContext ctx) =>
            QrResult(ShareLinks.Absolute(options.BaseUrl, ShareLinks.Car(slug)), format, qr, ctx));

        market.MapGet("qr/showrooms/{slug}", (string slug, string? format, IQrCodeService qr, MarketplacePublicOptions options, HttpContext ctx) =>
            QrResult(ShareLinks.Absolute(options.BaseUrl, ShareLinks.Showroom(slug)), format, qr, ctx));

        return app;
    }

    /// <summary>QR كـ SVG (افتراضي) أو PNG — المحتوى = الرابط الموحَّد (إصلاح B5).</summary>
    private static IResult QrResult(string url, string? format, IQrCodeService qr, HttpContext ctx)
    {
        if (string.Equals(format, "png", StringComparison.OrdinalIgnoreCase))
        {
            return Results.File(qr.RenderPng(url), "image/png");
        }

        return Results.Text(qr.RenderSvg(url), "image/svg+xml");
    }
}
