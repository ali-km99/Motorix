using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>مرجعيات مالية للشاشات: شجرة الحسابات (الحساب المقابل في الحركات) — قراءة فقط.</summary>
public static class FinanceReferenceEndpoints
{
    public static IEndpointRouteBuilder MapFinanceReferenceEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1/finance").RequireAuthorization();

        api.MapGet("/accounts", (IAppDbContext db, HttpContext ctx) =>
        {
            var items = db.Set<ChartOfAccounts>()
                .Where(a => a.IsActive)
                .OrderBy(a => a.Code)
                .Select(a => new { a.Id, a.Code, a.Name, a.AccountType, a.NormalSide })
                .ToList();
            return Results.Ok(ApiResponse<object>.Ok(items, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.AccountingView);

        return app;
    }
}
