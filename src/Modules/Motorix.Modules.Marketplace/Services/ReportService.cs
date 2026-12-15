using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// البلاغات (docs/01 §3.5): تقديم مفتوح للزوار + معالجة المشرف (تحقيق/سحب الإعلان/رفض).
/// السحب يوقف إعلان السيارة (ListingStatus=Paused) — إجراء قابل للعكس.
/// </summary>
public sealed class ReportService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    ICarReadModel cars) : IReportService
{
    public async Task<ReportDto> SubmitAsync(string slug, SubmitReportRequest request, CancellationToken ct)
    {
        if (!ReportReason.IsValid(request.Reason))
        {
            throw new AppValidationException("invalid report reason");
        }

        var car = await cars.GetStateBySlugAsync(slug, ct);
        if (car is null)
        {
            throw new NotFoundException("car not found");
        }

        var report = new Entities.ListingReports
        {
            CarId = car.Id,
            TenantId = car.TenantId,
            Reason = request.Reason,
            Details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim(),
            ReporterPhone = string.IsNullOrWhiteSpace(request.ReporterPhone) ? null : request.ReporterPhone.Trim(),
            ReporterEmail = string.IsNullOrWhiteSpace(request.ReporterEmail) ? null : request.ReporterEmail.Trim(),
            Status = ReportStatus.New,
            CreatedAt = clock.UtcNow,
        };
        db.Add(report);
        await db.SaveChangesAsync(ct);
        return Map(report);
    }

    public Task<IReadOnlyList<ReportDto>> ListAsync(int? status, CancellationToken ct)
    {
        var rows = db.Set<Entities.ListingReports>()
            .Where(r => status == null || r.Status == status)
            .OrderByDescending(r => r.CreatedAt)
            .ToList();
        return Task.FromResult<IReadOnlyList<ReportDto>>(rows.Select(Map).ToList());
    }

    public async Task<ReportDto> HandleAsync(long reportId, HandleReportRequest request, CancellationToken ct)
    {
        var reviewerId = currentUser.RequireUserId();
        var report = db.Set<Entities.ListingReports>().FirstOrDefault(r => r.Id == reportId);
        if (report is null)
        {
            throw new NotFoundException("report not found");
        }

        var action = request.Action.Trim().ToLowerInvariant();
        report.Status = action switch
        {
            "investigate" => ReportStatus.UnderInvestigation,
            "withdraw" => ReportStatus.ListingWithdrawn,
            "reject" => ReportStatus.Rejected,
            _ => throw new AppValidationException("action must be investigate, withdraw or reject"),
        };

        if (action == "withdraw")
        {
            _ = await cars.TrySetListingStatusAsync(report.CarId, 2, ct); // Paused — قابل للعكس
        }

        report.ResolutionNotes = string.IsNullOrWhiteSpace(request.ResolutionNotes) ? null : request.ResolutionNotes.Trim();
        report.ReviewedByUserId = reviewerId;
        report.ReviewedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Map(report);
    }

    private static ReportDto Map(Entities.ListingReports report) => new(
        report.Id,
        report.CarId,
        report.TenantId,
        report.Reason,
        report.Details,
        report.ReporterPhone,
        report.ReporterEmail,
        report.Status,
        report.ResolutionNotes,
        report.ReviewedByUserId,
        report.ReviewedAt,
        report.CreatedAt);
}
