using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// الفترات المحاسبية (docs/10 §2.7): عرض + إغلاق.
/// الإغلاق يتطلب `PeriodClose` حصراً (قرار 1 — ملحق 9) — لا `TreasuryManage` بديلاً عنها.
/// </summary>
public static class PeriodEndpoints
{
    public static IEndpointRouteBuilder MapPeriodEndpoints(this IEndpointRouteBuilder app)
    {
        var periods = app.MapGroup("/api/v1/finance/periods").RequireAuthorization();

        periods.MapGet(string.Empty, async (IPeriodService service, HttpContext ctx, CancellationToken ct) =>
        {
            var list = await service.ListAsync(ct);
            return Results.Ok(ApiResponse<IReadOnlyList<PeriodDto>>.Ok(list.Select(PeriodDto.From).ToList(), ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.AccountingView);

        periods.MapPost("{key}/close", async (string key, IPeriodService service, HttpContext ctx, CancellationToken ct) =>
        {
            var period = await service.CloseAsync(key, ct);
            return Results.Ok(ApiResponse<PeriodDto>.Ok(PeriodDto.From(period), ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.PeriodClose);

        return app;
    }
}
