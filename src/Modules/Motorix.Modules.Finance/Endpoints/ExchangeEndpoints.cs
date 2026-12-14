using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Exchanges;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// نقاط نهاية الصرافة (docs/10 §2.2 — /api/v1/finance/exchange-deals).
/// الإنشاء يتطلب مفتاح Idempotency-Key؛ التخصيصات تتبّع اقتصادي حصراً (لا تكلفة)؛
/// العكس بعد استهلاك اللوت مرفوض (SC-32).
/// </summary>
public static class ExchangeEndpoints
{
    public static IEndpointRouteBuilder MapExchangeEndpoints(this IEndpointRouteBuilder app)
    {
        var exchanges = app.MapGroup("/api/v1/finance/exchange-deals").RequireAuthorization();

        exchanges.MapPost(string.Empty, async (
            CreateExchangeDealRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            IExchangeDealService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/exchange-deals",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<ExchangeDealDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.ExchangeCreate);

        exchanges.MapGet("{id:long}", async (long id, IExchangeDealService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ExchangeDealDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        exchanges.MapPost("{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            IExchangeDealService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                ctx.Request.Headers["Idempotency-Key"].ToString(),
                "POST /api/v1/finance/exchange-deals/reverse",
                idempotency.HashRequest(request),
                token => service.ReverseAsync(id, request.Reason, token),
                ct);
            return Results.Ok(ApiResponse<DocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.ExchangeCreate);

        exchanges.MapPost("{id:long}/allocations", async (
            long id,
            AddAllocationRequest request,
            IExchangeDealService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<ExchangeAllocationDto>.Ok(await service.AddAllocationAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.ExchangeCreate);

        return app;
    }
}
