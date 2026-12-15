using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Services;

namespace Motorix.Modules.Platform.Endpoints;

/// <summary>
/// نقاط الاشتراكات والفوترة (المرحلة 12): إدارة المنصة (خطط/ميزات/اشتراكات/فواتير/دفعات)
/// + جانب المستأجر (خطتي/فواتيري). المصفوفة 31 بلا توسيع — حارس دور PlatformAdmin.
/// </summary>
public static class BillingEndpoints
{
    public static IEndpointRouteBuilder MapBillingRoutes(this IEndpointRouteBuilder app)
    {
        // ── جانب المستأجر ──
        var my = app.MapGroup("/api/v1/subscriptions").RequireAuthorization();

        my.MapGet("my", async (ISubscriptionService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SubscriptionDto?>.Ok(await service.GetMyAsync(ct), ctx.TraceIdentifier)));

        my.MapGet("plans", async (IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<PlanDto>>.Ok(await service.ListPlansAsync(ct), ctx.TraceIdentifier)));

        my.MapGet("my/invoices", async (IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<InvoiceDto>>.Ok(await service.ListAsync(null, null, ct), ctx.TraceIdentifier)));

        // ── إدارة المنصة ──
        var platform = app.MapGroup("/api/v1/platform").RequireAuthorization();

        platform.MapGet("plans", async (IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<PlanDto>>.Ok(await service.ListPlansAsync(ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("plans", async (CreatePlanRequest request, IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PlanDto>.Ok(await service.CreatePlanAsync(request, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("features", async (IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<FeatureDto>>.Ok(await service.ListFeaturesAsync(ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("features", async (CreateFeatureRequest request, IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<FeatureDto>.Ok(await service.CreateFeatureAsync(request, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("plans/{id:long}/features", async (long id, IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<PlanFeatureValueDto>>.Ok(await service.GetPlanFeaturesAsync(id, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPut("plans/{id:long}/features", async (long id, SetPlanFeaturesRequest request, IPlanService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<PlanFeatureValueDto>>.Ok(await service.SetPlanFeaturesAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("tenants/{id:long}/subscription", async (long id, ISubscriptionService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SubscriptionDto?>.Ok(await service.GetForTenantAsync(id, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("tenants/{id:long}/subscription", async (long id, AssignSubscriptionRequest request, ISubscriptionService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SubscriptionDto>.Ok(await service.AssignAsync(id, request.PlanId, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("subscriptions/{id:long}/end", async (long id, ISubscriptionService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<SubscriptionDto>.Ok(await service.EndAsync(id, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("invoices", async (long? tenantId, int? status, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<InvoiceDto>>.Ok(await service.ListAsync(tenantId, status, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("invoices", async (CreateInvoiceRequest request, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<InvoiceDto>.Ok(await service.CreateAsync(request, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("invoices/{id:long}", async (long id, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
        {
            var invoice = await service.GetAsync(id, ct);
            return invoice is null
                ? Results.NotFound(ApiResponse<InvoiceDto>.Fail(
                    new ApiError
                    {
                        Code = ErrorCodes.NotFound,
                        Message = "invoice not found",
                    },
                    ctx.TraceIdentifier))
                : Results.Ok(ApiResponse<InvoiceDto>.Ok(invoice, ctx.TraceIdentifier));
        })
            .RequireRole("PlatformAdmin");

        platform.MapPost("invoices/{id:long}/cancel", async (long id, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<InvoiceDto>.Ok(await service.CancelAsync(id, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("invoices/{id:long}/refund", async (long id, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<InvoiceDto>.Ok(await service.RefundAsync(id, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapGet("invoices/{id:long}/payments", async (long id, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<IReadOnlyList<PaymentDto>>.Ok(await service.ListPaymentsAsync(id, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        platform.MapPost("invoices/{id:long}/payments", async (long id, RecordPaymentRequest request, IInvoiceService service, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<PaymentDto>.Ok(await service.RecordPaymentAsync(id, request, ct), ctx.TraceIdentifier)))
            .RequireRole("PlatformAdmin");

        return app;
    }
}
