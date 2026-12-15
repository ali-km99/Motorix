using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>البلاغات: تقديم مفتوح للزوار + معالجة المشرف (تحقيق/سحب الإعلان/رفض) — docs/01 §3.5.</summary>
public interface IReportService
{
    Task<ReportDto> SubmitAsync(string slug, SubmitReportRequest request, CancellationToken ct);

    Task<IReadOnlyList<ReportDto>> ListAsync(int? status, CancellationToken ct);

    Task<ReportDto> HandleAsync(long reportId, HandleReportRequest request, CancellationToken ct);
}
