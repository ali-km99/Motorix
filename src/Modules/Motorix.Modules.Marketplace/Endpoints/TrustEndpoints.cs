using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Marketplace.Dtos;
using Motorix.Modules.Marketplace.Services;

namespace Motorix.Modules.Marketplace.Endpoints;

/// <summary>
/// نقاط الثقة والإدارة (المرحلة 11): مشاركات (SharingManage)، توثيق (مالك/مراجع منصة)،
/// معالجة بلاغات (مراجع منصة)، إحصاءات المستأجر. المصفوفة 31 بلا توسيع — أدوار وصلاحيات معتمدة فقط.
/// </summary>
public static class TrustEndpoints
{
    public static IEndpointRouteBuilder MapTrustRoutes(this IEndpointRouteBuilder app)
    {
        var carShares = app.MapGroup("/api/v1/cars").RequireAuthorization();

        carShares.MapPost("{id:long}/shares", async (long id, CreateShareRequest request, IShareService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ShareDto>.Ok(
                await service.CreateAsync(id, request.ContactAddress, request.ExpiresAt, ct),
                ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SharingManage);

        carShares.MapGet("{id:long}/shares", async (long id, IShareService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<ShareDto>>.Ok(
                await service.ListByCarAsync(id, ct),
                ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SharingManage);

        var shares = app.MapGroup("/api/v1/shares").RequireAuthorization();

        shares.MapDelete("{id:long}", async (long id, IShareService service, HttpContext ctx, CancellationToken ct) =>
        {
            var done = await service.DeactivateAsync(id, ct);
            return done
                ? Results.Ok(ApiResponse<object>.Ok(new { deactivated = true }, ctx.TraceIdentifier))
                : Results.NotFound(ApiResponse<object>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "share not found",
                    },
                    ctx.TraceIdentifier));
        })
            .RequirePermission(PermissionCatalog.SharingManage);

        shares.MapGet("{id:long}/contacts", async (long id, IShareService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<ContactSubmission>>.Ok(
                await service.GetContactsAsync(id, ct),
                ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SharingManage);

        var verification = app.MapGroup("/api/v1/tenants/verification").RequireAuthorization();

        verification.MapPost(string.Empty, async (SubmitVerificationRequest request, IVerificationService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<VerificationRequestDto>.Ok(
                await service.SubmitAsync(request, ct),
                ctx.TraceIdentifier)))
            .RequireRole("Owner");

        verification.MapGet(string.Empty, async (IVerificationService service, HttpContext ctx, CancellationToken ct) =>
        {
            var request = await service.GetMyAsync(ct);
            return request is null
                ? Results.NotFound(ApiResponse<VerificationRequestDto>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "no verification request",
                    },
                    ctx.TraceIdentifier))
                : Results.Ok(ApiResponse<VerificationRequestDto>.Ok(request, ctx.TraceIdentifier));
        });

        var platform = app.MapGroup("/api/v1/platform").RequireAuthorization();

        platform.MapGet("verifications", async (IVerificationService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<VerificationRequestDto>>.Ok(
                await service.ListPendingAsync(ct),
                ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("verifications/{id:long}/approve", async (long id, IVerificationService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<VerificationRequestDto>.Ok(
                await service.ApproveAsync(id, ct),
                ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("verifications/{id:long}/reject", async (long id, RejectVerificationRequest request, IVerificationService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<VerificationRequestDto>.Ok(
                await service.RejectAsync(id, request.Reason, ct),
                ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("reports", async (int? status, IReportService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<ReportDto>>.Ok(
                await service.ListAsync(status, ct),
                ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("reports/{id:long}/handle", async (long id, HandleReportRequest request, IReportService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ReportDto>.Ok(
                await service.HandleAsync(id, request, ct),
                ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        var analytics = app.MapGroup("/api/v1/analytics").RequireAuthorization();

        analytics.MapGet("marketplace", async (IEventService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<MarketplaceStatsDto>.Ok(
                await service.GetStatsAsync(ct),
                ctx.TraceIdentifier)));

        return app;
    }
}
