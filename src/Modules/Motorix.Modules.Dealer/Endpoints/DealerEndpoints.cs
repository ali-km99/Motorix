using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Dealer.Cars;
using Motorix.Modules.Dealer.Customers;
using Motorix.Modules.Dealer.Dtos;
using Motorix.Modules.Dealer.Entities;

namespace Motorix.Modules.Dealer.Endpoints;

/// <summary>نقاط نهاية المعرض: السيارات (دورة الإعلان + الصور + الميزات) والعملاء (المرحلة 3).</summary>
public static class DealerEndpoints
{
    public static IEndpointRouteBuilder MapDealerRoutes(this IEndpointRouteBuilder app)
    {
        var cars = app.MapGroup("/api/v1/cars").RequireAuthorization();

        cars.MapGet(string.Empty, async (int? page, int? pageSize, string? search, int? listingStatus, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PagedResult<CarDto>>.Ok(
                await service.ListAsync(page ?? 1, pageSize ?? 20, search, listingStatus, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsView);

        // حالات السيارات (مرجع عام — يُزرع في GlobalSeedData) لقوائم الاختيار في الفرونت.
        cars.MapGet("statuses", (IAppDbContext db, HttpContext ctx) =>
        {
            var items = db.Set<CarStatuses>().OrderBy(s => s.Id).Select(s => new { s.Id, s.Name }).ToList();
            return Results.Ok(ApiResponse<object>.Ok(items, ctx.TraceIdentifier));
        })
            .RequirePermission(PermissionCatalog.CarsView);

        cars.MapGet("{id:long}", async (long id, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CarDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsView);

        cars.MapPost(string.Empty, async (CreateCarRequest request, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CarDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsCreate);

        cars.MapPut("{id:long}", async (long id, UpdateCarRequest request, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CarDto>.Ok(await service.UpdateAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsEdit);

        cars.MapPost("{id:long}/status", async (long id, StatusChangeRequest request, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CarDto>.Ok(await service.ChangeStatusAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsEdit);

        cars.MapDelete("{id:long}", async (long id, ICarService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { deleted = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CarsDelete);

        cars.MapPost("{id:long}/images", async (long id, AddImageRequest request, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CarImageDto>.Ok(await service.AddImageAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsEdit);

        cars.MapPut("{id:long}/images/{imageId:long}/primary", async (long id, long imageId, ICarService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.SetPrimaryImageAsync(id, imageId, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { primary = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CarsEdit);

        cars.MapDelete("{id:long}/images/{imageId:long}", async (long id, long imageId, ICarService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.RemoveImageAsync(id, imageId, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { deleted = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CarsEdit);

        cars.MapGet("/features/list", async (ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<FeatureDto>>.Ok(await service.ListFeaturesAsync(ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CarsView);

        // إدارة القائمة المرجعية للميزات = المالك فقط (قرار 4 — ملحق 9) — الإسناد/الإزالة بـ CarsEdit
        cars.MapPost("/features", async (CreateFeatureRequest request, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<FeatureDto>.Ok(await service.CreateFeatureAsync(request, ct), ctx.TraceIdentifier)))
            .RequireRole("Owner", "PlatformAdmin");

        cars.MapPut("/features/{featureId:long}", async (long featureId, CreateFeatureRequest request, ICarService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<FeatureDto>.Ok(await service.UpdateFeatureAsync(featureId, request, ct), ctx.TraceIdentifier)))
            .RequireRole("Owner", "PlatformAdmin");

        cars.MapDelete("/features/{featureId:long}", async (long featureId, ICarService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.DeleteFeatureAsync(featureId, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { deleted = true }, ctx.TraceIdentifier));
        }).RequireRole("Owner", "PlatformAdmin");

        cars.MapPost("{id:long}/features/{featureId:long}", async (long id, long featureId, ICarService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.AssignFeatureAsync(id, featureId, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { assigned = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CarsEdit);

        cars.MapDelete("{id:long}/features/{featureId:long}", async (long id, long featureId, ICarService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.UnassignFeatureAsync(id, featureId, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { unassigned = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CarsEdit);

        var customers = app.MapGroup("/api/v1/customers").RequireAuthorization();

        customers.MapGet(string.Empty, async (int? page, int? pageSize, string? search, ICustomerService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PagedResult<CustomerDto>>.Ok(
                await service.ListAsync(page ?? 1, pageSize ?? 20, search, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CustomersView);

        customers.MapGet("{id:long}", async (long id, ICustomerService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CustomerDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CustomersView);

        customers.MapPost(string.Empty, async (CreateCustomerRequest request, ICustomerService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CustomerDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CustomersCreate);

        customers.MapPut("{id:long}", async (long id, UpdateCustomerRequest request, ICustomerService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CustomerDto>.Ok(await service.UpdateAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.CustomersEdit);

        customers.MapDelete("{id:long}", async (long id, ICustomerService service, HttpContext ctx, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return Results.Ok(ApiResponse<object>.Ok(new { deleted = true }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.CustomersDelete);

        return app;
    }
}
