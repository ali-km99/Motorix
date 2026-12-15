using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Endpoints;

/// <summary>
/// دورة تصحيح المستندات (docs/10 §2.1 — 07 §6): عكس/بديل بتصحيح موثّق — لا تعديل ولا حذف.
/// المسارات الإجرائية في docs/10 اختيارية هنا؛ التصحيح متاح من مسارات المستندات مباشرة.
/// </summary>
public static class FinanceDocumentEndpoints
{
    public static IEndpointRouteBuilder MapFinanceDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var docs = app.MapGroup("/api/v1/finance/documents").RequireAuthorization();

        // قوائم المستندات (إعادة صياغة العقد — OD-6/المرحلة 14): فلاتر نوع/حالة/تاريخ/بحث/طرف + ترقيم 1–50 (B13).
        docs.MapGet(string.Empty, (int? docType, int? status, DateTime? from, DateTime? to, string? search, string? party, int? page, int? pageSize, IAppDbContext db, HttpContext ctx) =>
        {
            var currentUser = ctx.RequestServices.GetRequiredService<ICurrentUser>();
            EndpointPermissionExtensions.EnsurePermission(currentUser, FinanceDocumentQuery.RequiredPermission(docType));
            var result = FinanceDocumentQuery.List(db, docType, status, from, to, search, party, page ?? 1, pageSize ?? 20);
            return Results.Ok(ApiResponse<PagedResult<DocumentDto>>.Ok(result, ctx.TraceIdentifier));
        });

        docs.MapGet("{id:long}", (long id, IAppDbContext db, HttpContext ctx) =>
        {
            var document = db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == id)
                ?? throw new NotFoundException("document not found");
            return Results.Ok(ApiResponse<DocumentDto>.Ok(DocumentDto.From(document), ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.AccountingView);

        docs.MapGet("{id:long}/effects", (long id, IAppDbContext db, HttpContext ctx) =>
        {
            var document = db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == id)
                ?? throw new NotFoundException("document not found");
            var entries = db.Set<CashboxEntries>().Where(e => e.DocumentId == id).OrderBy(e => e.SequenceNo).ToList();
            var journal = db.Set<JournalEntries>().Where(j => j.DocumentId == id).OrderBy(j => j.EntryNumber)
                .Select(j => new
                {
                    j.Id,
                    j.EntryNumber,
                    j.EntryDate,
                    j.Description,
                    j.IsReversal,
                    j.ReversalOfEntryId,
                    Lines = db.Set<JournalLines>().Where(l => l.EntryId == j.Id).OrderBy(l => l.LineNo).ToList(),
                })
                .ToList();
            return Results.Ok(ApiResponse<object>.Ok(new { document = DocumentDto.From(document), entries, journal }, ctx.TraceIdentifier));
        }).RequirePermission(PermissionCatalog.AccountingView);

        docs.MapPost("{id:long}/post", async (long id, IDocumentEngine engine, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(DocumentDto.From(await engine.PostAsync(id, ct)), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryManage);

        docs.MapPost("{id:long}/reverse", async (long id, ReverseRequest request, IDocumentEngine engine, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(DocumentDto.From(await engine.ReverseAsync(id, request.Reason, ct)), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryManage);

        docs.MapPost("{id:long}/replace", async (long id, ReverseRequest request, IDocumentEngine engine, HttpContext ctx, CancellationToken ct) =>
            Results.Ok(ApiResponse<DocumentDto>.Ok(DocumentDto.From(await engine.ReplaceAsync(id, request.Reason, ct)), ctx.TraceIdentifier)))
            .RequirePermission(PermissionCatalog.TreasuryManage);

        return app;
    }
}
