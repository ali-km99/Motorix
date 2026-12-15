using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;

namespace Motorix.Modules.Finance.Reports;

/// <summary>
/// تقارير الأرباح (07 §8.2): الربح الخام = الإيراد − snapshot COGS (تاريخي لا يتحرك)؛
/// تعديلات ما بعد البيع تُعرض سطوراً منفصلة في «الربح المعدَّل»؛ وصافي الربح من القيود.
/// </summary>
public sealed class FinanceReportsService : IFinanceReportsService
{
    private readonly IAppDbContext _db;

    public FinanceReportsService(IAppDbContext db)
    {
        _db = db;
    }

    public Task<ProfitReportDto> ProfitAsync(DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var sales = _db.Set<FinancialDocuments>()
            .Where(d => d.DocType == (int)DocType.Sale && d.Status == (int)DocumentStatus.Posted && d.DocDate >= from && d.DocDate <= to)
            .OrderBy(d => d.DocDate)
            .ToList();

        var lines = new List<ProfitLineDto>();
        var revenue = 0m;
        var cogsSnapshots = 0m;
        foreach (var sale in sales)
        {
            var details = _db.Set<SaleDetails>().FirstOrDefault(s => s.SaleDocumentId == sale.Id);
            var carId = details?.CarId ?? 0;
            var postSale = FinancialPrecision.RoundAmount(_db.Set<VehicleCostComponents>()
                .Where(c => c.CarId == carId && c.ComponentClass == 5 && !c.IsReversed)
                .Select(c => (decimal?)c.FunctionalAmount)
                .Sum() ?? 0);
            var cogs = details?.CogsSnapshot ?? 0;
            var gross = details?.GrossProfitSnapshot ?? FinancialPrecision.RoundAmount(sale.FunctionalAmount - cogs);
            revenue += sale.FunctionalAmount;
            cogsSnapshots += cogs;
            lines.Add(new ProfitLineDto(sale.Id, sale.DocNumber, sale.DocDate, carId, sale.FunctionalAmount, cogs, gross, postSale, FinancialPrecision.RoundAmount(gross - postSale)));
        }

        revenue = FinancialPrecision.RoundAmount(revenue);
        cogsSnapshots = FinancialPrecision.RoundAmount(cogsSnapshots);
        var grossProfit = FinancialPrecision.RoundAmount(revenue - cogsSnapshots);
        var postSaleAdjustments = FinancialPrecision.RoundAmount(lines.Sum(l => l.PostSaleAdjustments));
        var adjustedProfit = FinancialPrecision.RoundAmount(grossProfit - postSaleAdjustments);
        var realizedFx = NetDebitInPeriod(from, to, AccountCodes.FxRealized);
        var operatingExpenses = NetDebitInPeriod(from, to, AccountCodes.OperatingExpenses);
        var commissions = NetDebitInPeriod(from, to, AccountCodes.ExchangeCommissions);
        var cogsFromJournals = NetDebitInPeriod(from, to, AccountCodes.Cogs);
        var revenueFromJournals = NetCreditInPeriod(from, to, AccountCodes.SalesRevenue);
        var netProfit = FinancialPrecision.RoundAmount(revenueFromJournals - cogsFromJournals - operatingExpenses - commissions - realizedFx);

        return Task.FromResult(new ProfitReportDto(
            from,
            to,
            revenue,
            cogsSnapshots,
            grossProfit,
            postSaleAdjustments,
            adjustedProfit,
            realizedFx,
            operatingExpenses,
            netProfit,
            lines));
    }

    public Task<FxReportDto> FxAsync(DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        var realized = NetDebitInPeriod(from, to, AccountCodes.FxRealized);
        var unrealized = NetDebitInPeriod(from, to, AccountCodes.FxUnrealized);
        return Task.FromResult(new FxReportDto(from, to, realized, unrealized));
    }

    private decimal NetDebitInPeriod(DateTime from, DateTime to, string accountCode)
    {
        var accountId = _db.Set<ChartOfAccounts>().Where(a => a.Code == accountCode).Select(a => a.Id).FirstOrDefault();
        var entryIds = _db.Set<JournalEntries>().Where(j => j.EntryDate >= from && j.EntryDate <= to).Select(j => j.Id).ToList();
        return FinancialPrecision.RoundAmount(_db.Set<JournalLines>()
            .Where(l => entryIds.Contains(l.EntryId) && l.AccountId == accountId)
            .Select(l => (decimal?)(l.Debit - l.Credit))
            .Sum() ?? 0);
    }

    private decimal NetCreditInPeriod(DateTime from, DateTime to, string accountCode)
    {
        var accountId = _db.Set<ChartOfAccounts>().Where(a => a.Code == accountCode).Select(a => a.Id).FirstOrDefault();
        var entryIds = _db.Set<JournalEntries>().Where(j => j.EntryDate >= from && j.EntryDate <= to).Select(j => j.Id).ToList();
        return FinancialPrecision.RoundAmount(_db.Set<JournalLines>()
            .Where(l => entryIds.Contains(l.EntryId) && l.AccountId == accountId)
            .Select(l => (decimal?)(l.Credit - l.Debit))
            .Sum() ?? 0);
    }
}
