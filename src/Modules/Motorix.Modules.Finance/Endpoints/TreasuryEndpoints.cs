using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// نقاط نهاية الخزينة (docs/10 §2.1 — /api/v1/treasury): رؤية + إعداد + أوامر نقدية.
/// الأوامر النقدية إنشاء+ترقيل ذرية وتتطلب مفتاح Idempotency-Key (SC-22/37).
/// </summary>
public static class TreasuryEndpoints
{
    public static IEndpointRouteBuilder MapTreasuryEndpoints(this IEndpointRouteBuilder app)
    {
        var treasury = app.MapGroup("/api/v1/treasury").RequireAuthorization();

        treasury.MapGet("/cashboxes", async (ICashboxService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<CashboxDto>>.Ok(await service.ListAsync(ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryView);

        treasury.MapPost("/cashboxes", async (CreateCashboxRequest request, ICashboxService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CashboxDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryManage);

        treasury.MapPatch("/cashboxes/{id:long}", async (long id, UpdateCashboxRequest request, ICashboxService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CashboxDto>.Ok(await service.UpdateAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryManage);

        treasury.MapGet("/cashboxes/{id:long}/balance", async (long id, DateTime? asOf, ICashboxService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<BalanceDto>.Ok(await service.GetBalanceAsync(id, asOf, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryView);

        treasury.MapPost("/cashboxes/{id:long}/opening-balance", async (
            long id,
            OpeningBalanceRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICashboxService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/treasury/cashboxes/opening-balance",
                idempotency.HashRequest(request),
                token => service.CreateOpeningBalanceAsync(request with { CashboxId = id }, token),
                ct);
            return Results.Ok(ApiResponse<DocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.TreasuryManage);

        treasury.MapGet("/cashboxes/{id:long}/entries", async (long id, DateTime? from, DateTime? to, ICashboxService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<CashboxEntryDto>>.Ok(await service.GetEntriesAsync(id, from, to, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryView);

        treasury.MapGet("/cashboxes/{id:long}/lots", async (long id, ICashboxService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<LotsResponse>.Ok(await service.GetLotsAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryView);

        treasury.MapPost("/cashboxes/{id:long}/entries", async (
            long id,
            CashEntryRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICashboxService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/treasury/cashboxes/entries",
                idempotency.HashRequest(request),
                token => service.CreateEntryAsync(id, request, token),
                ct);
            return Results.Ok(ApiResponse<DocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.TreasuryManage);

        treasury.MapPost("/cashboxes/{id:long}/rebuild-cache", async (long id, ICashboxService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.RebuildCacheAsync(id, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { rebuilt = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.TreasuryManage);

        treasury.MapPost("/transfers", async (
            TransferRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICashboxService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/treasury/transfers",
                idempotency.HashRequest(request),
                token => service.TransferAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<DocumentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.TreasuryManage);

        return app;
    }
}
