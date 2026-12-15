using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Reports;

/// <summary>تقارير المرحلة 9 (07 §8 — docs/10 §2.6): أرباح + «ربح معدَّل» + فروقات عملة.</summary>
public interface IFinanceReportsService
{
    Task<ProfitReportDto> ProfitAsync(DateTime from, DateTime to, CancellationToken cancellationToken = default);

    Task<FxReportDto> FxAsync(DateTime from, DateTime to, CancellationToken cancellationToken = default);
}
