using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Costs;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Payments;
using Motorix.Modules.Finance.Reports;
using Motorix.Modules.Finance.Sales;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// نقاط نهاية المبيعات والتحصيل وCOGS (docs/10 §2.6 — /api/v1/finance):
/// بيع بsnapshot تاريخي، تحصيل (direction=in — مسار مستقل عن دفعات الموردين)،
/// تعديلات ما بعد البيع بشروط OD-3 الستة، وتقارير الربح/التكلفة النقدية/فروقات العملة.
/// </summary>
public static class SalesEndpoints
{
    public static IEndpointRouteBuilder MapSalesEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1/finance").RequireAuthorization();

        api.MapPost("/sales", async (
            CreateSaleRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ISaleService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/sales",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<SaleDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.SalesCreate);

        api.MapGet("/sales/{id:long}", async (long id, ISaleService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SaleDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SalesView);

        api.MapPost("/sales/{id:long}/post", async (
            long id,
            ISaleService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                ctx.Request.Headers["Idempotency-Key"].ToString(),
                "POST /api/v1/finance/sales/post",
                idempotency.HashRequest(id),
                token => service.PostAsync(id, token),
                ct);
            return Results.Ok(ApiResponse<SaleDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.SalesCreate);

        api.MapPost("/sales/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            ISaleService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SalesCreate);

        // التحصيل (direction=in) — مسار مستقل عن دفعات الموردين (توثيق الانحراف في 09)
        api.MapPost("/collections", async (
            CreateCollectionRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICustomerPaymentService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/collections",
                idempotency.HashRequest(request),
                token => service.CollectAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<CollectionDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.SalesCreate);

        api.MapGet("/collections/{id:long}", async (long id, ICustomerPaymentService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CollectionDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SalesView);

        api.MapPost("/collections/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            ICustomerPaymentService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.SalesCreate);

        api.MapPost("/cogs-adjustments", async (
            CreateCogsAdjustmentRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICogsAdjustmentService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/cogs-adjustments",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<CogsAdjustmentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CogsAdjust);

        api.MapGet("/cogs-adjustments/{id:long}", async (long id, ICogsAdjustmentService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CogsAdjustmentDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/reports/profit", async (
            [FromQuery] DateTime from,
            [FromQuery] DateTime to,
            IFinanceReportsService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<ProfitReportDto>.Ok(await service.ProfitAsync(from, to, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/reports/cash-cost", async (
            [FromQuery] long carId,
            ICarCostService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<CarCostReportDto>.Ok(await service.GetCostAsync(carId, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/reports/fx", async (
            [FromQuery] DateTime from,
            [FromQuery] DateTime to,
            IFinanceReportsService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<FxReportDto>.Ok(await service.FxAsync(from, to, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        return app;
    }
}
