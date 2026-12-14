using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Payments;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// نقاط نهاية المشتريات والموردين (docs/10 §2.3 — /api/v1/finance):
/// موردون + فواتير شراء + دفعات + أقساط + كشوف الأرصدة المشتقة.
/// كل طلب يولّد أثراً مالياً يتطلب Idempotency-Key (منع التكرار — SC-22/37).
/// </summary>
public static class PurchasesEndpoints
{
    public static IEndpointRouteBuilder MapPurchasesEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1/finance").RequireAuthorization();

        // الموردون
        api.MapPost("/suppliers", async (CreateSupplierRequest request, ISupplierService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SupplierDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapPatch("/suppliers/{id:long}", async (long id, UpdateSupplierRequest request, ISupplierService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SupplierDto>.Ok(await service.UpdateAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapGet("/suppliers", async (ISupplierService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<SupplierDto>>.Ok(await service.ListAsync(ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/suppliers/{id:long}", async (long id, ISupplierService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SupplierDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/suppliers/{id:long}/balance", async (long id, ISupplierService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SupplierBalanceDto>.Ok(await service.GetBalanceAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapGet("/customers/{id:long}/balance", async (long id, ISupplierService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<CustomerBalanceDto>.Ok(await service.GetCustomerBalanceAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        // فواتير الشراء
        api.MapPost("/purchase-invoices", async (
            CreatePurchaseInvoiceRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            IPurchaseInvoiceService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/purchase-invoices",
                idempotency.HashRequest(request),
                token => service.CreateDraftAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<PurchaseInvoiceDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapGet("/purchase-invoices/{id:long}", async (long id, IPurchaseInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PurchaseInvoiceDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapPost("/purchase-invoices/{id:long}/post", async (long id, IPurchaseInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PurchaseInvoiceDto>.Ok(await service.PostAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapPost("/purchase-invoices/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            IPurchaseInvoiceService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapPost("/purchase-invoices/{id:long}/replace", async (
            long id,
            ReplacePurchaseInvoiceRequest request,
            IPurchaseInvoiceService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<PurchaseInvoiceDto>.Ok(await service.ReplaceAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        // الدفعات
        api.MapPost("/payments", async (
            CreatePaymentRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            IPaymentService service,
            IIdempotencyService idempotency,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await idempotency.ExecuteAsync(
                idempotencyKey ?? string.Empty,
                "POST /api/v1/finance/payments",
                idempotency.HashRequest(request),
                token => service.CreateAsync(request, token),
                ct);
            return Results.Ok(ApiResponse<PaymentDto>.Ok(result, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapGet("/payments/{id:long}", async (long id, IPaymentService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PaymentDto>.Ok(await service.GetAsync(id, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        api.MapPost("/payments/{id:long}/reverse", async (
            long id,
            ReverseRequest request,
            IPaymentService service,
            HttpContext ctx,
            CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(await service.ReverseAsync(id, request.Reason, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        // الأقساط (OD-5)
        api.MapPost("/installments", async (CreateInstallmentsRequest request, IInstallmentService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<InstallmentDto>>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.PurchasesManage);

        api.MapGet("/installments", async (long targetDocumentId, IInstallmentService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<InstallmentDto>>.Ok(await service.GetAsync(targetDocumentId, ct), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.AccountingView);

        return app;
    }
}
