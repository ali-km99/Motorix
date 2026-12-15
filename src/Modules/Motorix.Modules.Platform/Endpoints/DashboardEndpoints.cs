using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Services;

namespace Motorix.Modules.Platform.Endpoints;

/// <summary>
/// نقاط لوحة المنصة (المرحلة 13): مؤشرات + إدارة المعارض وحالاتهم + إحصاءات السوق —
/// كلها بحارس دور PlatformAdmin (المصفوفة 31 بلا توسيع).
/// </summary>
public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardRoutes(this IEndpointRouteBuilder app)
    {
        var platform = app.MapGroup("/api/v1/platform").RequireAuthorization();

        platform.MapGet("dashboard", async (IDashboardService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PlatformDashboardDto>.Ok(await service.GetDashboardAsync(ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("showrooms", async (string? city, bool? verified, string? q, IDashboardService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<ShowroomAdminItem>>.Ok(
                await service.ListShowroomsAsync(
                    new ShowroomFilterSpec
                    {
                        City = city,
                        Verified = verified,
                        Q = q,
                    },
                    ct),
                ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("showrooms/{id:long}", async (long id, IDashboardService service, HttpContext ctx, CancellationToken ct) =>
        {
            var showroom = await service.GetShowroomAsync(id, ct);
            return showroom is null
                ? Results.NotFound(ApiResponse<ShowroomAdminItem>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "showroom not found",
                    },
                    ctx.TraceIdentifier))
                : Results.Ok(ApiResponse<ShowroomAdminItem>.Ok(showroom, ctx.TraceIdentifier));
        })
            .RequireRole("PlatformAdmin");

        platform.MapPost("showrooms/{id:long}/status", async (long id, SetShowroomStatusRequest request, IDashboardService service, HttpContext ctx, CancellationToken ct) =>
        {
            var showroom = await service.SetShowroomStatusAsync(id, request.Status, request.IsActive, ct);
            return showroom is null
                ? Results.NotFound(ApiResponse<ShowroomAdminItem>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "showroom not found",
                    },
                    ctx.TraceIdentifier))
                : Results.Ok(ApiResponse<ShowroomAdminItem>.Ok(showroom, ctx.TraceIdentifier));
        })
            .RequireRole("PlatformAdmin");

        return app;
    }
}
