using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Costs;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// نقاط نهاية التكاليف والتوزيع (docs/10 §2.4 — /api/v1/finance): مستندات تكلفة،
/// توزيع قبل الترحيل بسبع طرق، تعديل التوزيع بعد الترحيل (صفر حركات خزينة)، وتقرير تكلفة السيارة.
/// </summary>
public static class CostsEndpoints
{
    public static IEndpointRouteBuilder MapCostsEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1/finance").RequireAuthorization();

        api.MapPost("/cost-documents", async (
            CreateCostDocumentRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICostDocumentService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/cost-documents",
                idempotency.HashRequest(request),
                token => service.CreateDraftAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<CostDocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CostsManage);

        api.MapPut("/cost-documents/{id:long}/allocations", async (
            long id,
            UpdateCostAllocationsRequest request,
            ICostDocumentService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<CostDocumentDto>.Ok(await service.UpdateAllocationsAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CostsManage);

        api.MapGet("/cost-documents/{id:long}", async (long id, ICostDocumentService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CostDocumentDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapPost("/cost-documents/{id:long}/post", async (
            long id,
            ICostDocumentService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                ctx.Request.Headers["Idempotency-Key"].ToString(),
                "POST /api/v1/finance/cost-documents/post",
                idempotency.HashRequest(id),
                token => service.PostAsync(id, token),
                ct);
            return Results.Ok(ApiResponse<CostDocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CostsManage);

        api.MapPost("/cost-documents/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            ICostDocumentService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CostsManage);

        api.MapPost("/allocation-adjustments", async (
            CreateAllocationAdjustmentRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICostAdjustmentService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/allocation-adjustments",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<CostDocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CostsManage);

        api.MapGet("/cars/{id:long}/cost", async (long id, ICarCostService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CarCostReportDto>.Ok(await service.GetCostAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        return app;
    }
}
