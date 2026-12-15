using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;

namespace Motorix.Modules.Finance.Costs;

/// <summary>
/// تقرير تكلفة السيارة (07 §8 — OD-4):
/// - LandedCost = مجموع المكوّنات غير المعكوسة (باستثناء PostSaleAdjustment) بسعر المعاملة عند الاعتراف.
/// - التكلفة النقدية الفعلية = LandedCost + فروقات العملة المحققة المنسوبة للسيارة (حصة كل مستند)
///   ± فرق التوقيت — والعمودان يُعرضان معاً مع الجسر (لا تضارب أبداً).
/// - «من أين جاء كل مبلغ» = دفتر المكوّنات الكامل بمصدر كل سطر.
/// </summary>
public sealed class CarCostService : ICarCostService
{
    private readonly IAppDbContext _db;

    public CarCostService(IAppDbContext db)
    {
        _db = db;
    }

    public Task<CarCostReportDto> GetCostAsync(long carId, CancellationToken cancellationToken = default)
    {
        var rows = _db.Set<VehicleCostComponents>()
            .Where(c => c.CarId == carId)
            .OrderBy(c => c.Id)
            .ToList();
        if (rows.Count == 0)
        {
            throw new NotFoundException("car has no cost components");
        }

        var landedClasses = new[] { 0, 1, 2, 3, 4 };
        var landed = rows.Where(c => !c.IsReversed && landedClasses.Contains(c.ComponentClass)).ToList();
        var landedCost = FinancialPrecision.RoundAmount(landed.Sum(c => c.FunctionalAmount));

        // الجسر: فرق العملة المحقق على مستندي كل مكوّن × حصة السيارة من ذلك المستند
        var bridge = 0m;
        foreach (var group in landed.GroupBy(c => c.SourceDocumentId))
        {
            var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == group.Key);
            if (document is null || document.FunctionalAmount == 0)
            {
                continue;
            }

            var entryIds = _db.Set<JournalEntries>().Where(j => j.DocumentId == group.Key).Select(j => j.Id).ToList();
            var fxAccountId = _db.Set<ChartOfAccounts>().Where(a => a.Code == AccountCodes.FxRealized).Select(a => a.Id).FirstOrDefault();
            var fxDelta = _db.Set<JournalLines>()
                .Where(l => entryIds.Contains(l.EntryId) && l.AccountId == fxAccountId)
                .Select(l => (decimal?)(l.Debit - l.Credit))
                .Sum() ?? 0;
            var carShare = group.Sum(c => c.FunctionalAmount) / document.FunctionalAmount;
            bridge += fxDelta * carShare;
        }

        bridge = FinancialPrecision.RoundAmount(bridge);
        var components = rows
            .Select(c => new CostComponentDto(
                c.Id,
                c.ComponentClass,
                c.SourceDocumentId,
                _db.Set<FinancialDocuments>().Where(d => d.Id == c.SourceDocumentId).Select(d => d.DocNumber).FirstOrDefault(),
                c.CurrencyCode,
                c.OriginalAmount,
                c.RecognitionRate,
                c.FunctionalAmount,
                c.RecognizedAt,
                c.IsReversed))
            .ToList();

        return Task.FromResult(new CarCostReportDto(
            carId,
            landedCost,
            FinancialPrecision.RoundAmount(landedCost + bridge),
            bridge,
            components));
    }
}
