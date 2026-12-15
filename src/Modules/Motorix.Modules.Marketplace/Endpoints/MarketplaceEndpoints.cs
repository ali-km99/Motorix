using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;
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

        return app;
    }
}
