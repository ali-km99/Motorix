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
/// نقاط نهاية المصروفات التشغيلية (docs/10 §2.5 — /api/v1/finance): تصنيف + مصروف
/// فوري من خزينة أو آجل على مورد — لا يدخل LandedCost إطلاقاً. صلاحيات المصفوفة
/// المعتمدة (31): ExpensesCreate/View/Edit.
/// </summary>
public static class ExpenseEndpoints
{
    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1/finance").RequireAuthorization();

        api.MapPost("/expense-categories", async (
            CreateExpenseCategoryRequest request,
            IExpenseService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<ExpenseCategoryDto>.Ok(await service.CreateCategoryAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.ExpensesCreate);

        api.MapGet("/expense-categories", async (IExpenseService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<ExpenseCategoryDto>>.Ok(await service.ListCategoriesAsync(ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.ExpensesView);

        api.MapPost("/expenses", async (
            CreateExpenseRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            IExpenseService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/expenses",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<ExpenseDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.ExpensesCreate);

        api.MapGet("/expenses/{id:long}", async (long id, IExpenseService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<ExpenseDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.ExpensesView);

        api.MapPost("/expenses/{id:long}/post", async (
            long id,
            IExpenseService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                ctx.Request.Headers["Idempotency-Key"].ToString(),
                "POST /api/v1/finance/expenses/post",
                idempotency.HashRequest(id),
                token => service.PostAsync(id, token),
                ct);
            return Results.Ok(ApiResponse<ExpenseDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.ExpensesCreate);

        api.MapPost("/expenses/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            IExpenseService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.ExpensesEdit);

        return app;
    }
}
