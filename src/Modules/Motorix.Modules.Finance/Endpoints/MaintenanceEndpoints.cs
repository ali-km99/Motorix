using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Maintenance;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// نقاط نهاية الصيانة (docs/10 §2.5 — /api/v1/finance): مراكز + أوامر صيانة بمعالجتَي
/// رأسمالي/تشغيلي؛ الدفعات عبر POST /finance/payments (إسناد لأمر الصيانة) ولا تُنشئ تكلفة.
/// </summary>
public static class MaintenanceEndpoints
{
    public static IEndpointRouteBuilder MapMaintenanceEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1/finance").RequireAuthorization();

        api.MapPost("/maintenance-centers", async (
            CreateMaintenanceCenterRequest request,
            IMaintenanceCenterService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<MaintenanceCenterDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CostsManage);

        api.MapGet("/maintenance-centers", async (IMaintenanceCenterService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<MaintenanceCenterDto>>.Ok(await service.ListAsync(ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/maintenance-centers/{id:long}", async (long id, IMaintenanceCenterService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<MaintenanceCenterDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapPost("/maintenance-orders", async (
            CreateMaintenanceOrderRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            IMaintenanceOrderService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/maintenance-orders",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<MaintenanceOrderDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CostsManage);

        api.MapGet("/maintenance-orders/{id:long}", async (long id, IMaintenanceOrderService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<MaintenanceOrderDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapPost("/maintenance-orders/{id:long}/post", async (
            long id,
            IMaintenanceOrderService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                ctx.Request.Headers["Idempotency-Key"].ToString(),
                "POST /api/v1/finance/maintenance-orders/post",
                idempotency.HashRequest(id),
                token => service.PostAsync(id, token),
                ct);
            return Results.Ok(ApiResponse<MaintenanceOrderDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CostsManage);

        api.MapPost("/maintenance-orders/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            IMaintenanceOrderService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CostsManage);

        return app;
    }
}
