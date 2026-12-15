using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;

namespace Motorix.Modules.Finance.Costs;

/// <summary>
/// التقرير المزدوج للسيارة (07 §8.3 — OD-4/SC-47):
/// - التكلفة المحاسبية = LandedCost (المكوّنات بسعر المعاملة عند الاعتراف).
/// - التكلفة النقدية الفعلية = ما دُفع فعلاً لاقتناء العملة المحملة على السيارة:
///   التخصيصات (ExchangeDealAllocations) بأسعار اللوتات الفعلية + الاستهلاك غير
///   المُخصص بقيمة MWA — والعمودان يُعرضان معاً مع جسر «فروقات العملة/التوقيت»
///   = الفرق (هوية حتمية — لا تضارب أبداً).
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

        // الاستهلاك الفعلي: أحداث الصرف على مستندات السيارة (دفعات + مخرجات فورية)
        var consumedEvents = new List<(string Currency, decimal Units, decimal MwaFunctional)>();
        foreach (var group in landed.GroupBy(c => c.SourceDocumentId))
        {
            var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == group.Key);
            if (document is null || document.FunctionalAmount == 0)
            {
                continue;
            }

            var carShare = group.Sum(c => c.FunctionalAmount) / document.FunctionalAmount;

            // مخرجات نقدية فورية على المستند (بقيمة MWA المحجوزة عند الخروج)
            foreach (var entry in _db.Set<CashboxEntries>().Where(e => e.DocumentId == group.Key && e.Direction == (int)CashboxEntryDirection.Out).ToList())
            {
                var entryIds = _db.Set<JournalEntries>().Where(j => j.DocumentId == group.Key).Select(j => j.Id).ToList();
                var cashAccountId = _db.Set<ChartOfAccounts>().Where(a => a.Code == AccountCodes.Cash).Select(a => a.Id).FirstOrDefault();
                var cashLine = _db.Set<JournalLines>()
                    .Where(l => entryIds.Contains(l.EntryId) && l.AccountId == cashAccountId && l.CashboxId == entry.CashboxId && l.Credit > 0)
                    .Select(l => (decimal?)l.Credit)
                    .FirstOrDefault() ?? 0;
                if (entry.Amount > 0 && cashLine > 0)
                {
                    consumedEvents.Add((document.CurrencyCode, FinancialPrecision.RoundAmount(entry.Amount * carShare), FinancialPrecision.RoundAmount(cashLine * carShare)));
                }
            }

            // دفعات مُسنَدة للمستند (الاستهلاك الفعلي = الأصل المدفوع بسعر الدفعة MWA)
            foreach (var application in _db.Set<PaymentApplications>().Where(a => a.TargetDocumentId == group.Key).ToList())
            {
                var payment = _db.Set<FinancialDocuments>().FirstOrDefault(p => p.Id == application.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted);
                if (payment is null || payment.OriginalAmount <= 0)
                {
                    continue;
                }

                var mwaPerUnit = payment.FunctionalAmount / payment.OriginalAmount;
                consumedEvents.Add((payment.CurrencyCode,
                    FinancialPrecision.RoundAmount(application.AppliedOriginal * carShare),
                    FinancialPrecision.RoundAmount(application.AppliedOriginal * carShare * mwaPerUnit)));
            }
        }

        // تخصيصات السيارة بأسعار اللوتات الفعلية (07 §8.3)
        var allocationPools = new List<(string Currency, decimal Rate, decimal Remaining)>();
        foreach (var allocation in _db.Set<ExchangeDealAllocations>()
            .Where(a => a.TargetType == 0 && a.TargetCarId == carId)
            .OrderBy(a => a.Id)
            .ToList())
        {
            var lots = _db.Set<CurrencyLots>().Where(l => l.SourceDocumentId == allocation.DealDocumentId && l.UnitsReceived > 0).ToList();
            string currency;
            decimal rate;
            if (lots.Count > 0)
            {
                currency = lots[0].CurrencyCode;
                rate = FinancialPrecision.RoundRate(lots.Sum(l => l.BookCostFunctional) / lots.Sum(l => l.UnitsReceived));
            }
            else
            {
                var detail = _db.Set<ExchangeDealDetails>().FirstOrDefault(d => d.DealDocumentId == allocation.DealDocumentId);
                currency = _db.Set<Entities.Cashboxes>().Where(c => c.Id == (detail != null ? detail.ReceivedCashboxId : 0)).Select(c => c.CurrencyCode).FirstOrDefault() ?? string.Empty;
                rate = detail?.EffectiveRate ?? 0;
            }

            if (rate > 0 && currency.Length > 0)
            {
                allocationPools.Add((currency, rate, allocation.AllocatedReceivedUnits));
            }
        }

        var allocatedCashCost = 0m;
        var mwaConsumedCost = 0m;
        foreach (var consumed in consumedEvents)
        {
            var unitsLeft = consumed.Units;
            var mwaPerUnit = consumed.Units > 0 ? consumed.MwaFunctional / consumed.Units : 0m;
            for (var i = 0; i < allocationPools.Count && unitsLeft > 0; i++)
            {
                var pool = allocationPools[i];
                if (pool.Currency != consumed.Currency || pool.Remaining <= 0)
                {
                    continue;
                }

                // الجزء المستهلك من التخصيص يُحتسب بسعر اللوت؛ الباقي من الحدث بقيمة MWA
                var use = Math.Min(unitsLeft, pool.Remaining);
                allocatedCashCost += use * pool.Rate;
                unitsLeft -= use;
                allocationPools[i] = (pool.Currency, pool.Rate, pool.Remaining - use);
            }

            mwaConsumedCost += unitsLeft * mwaPerUnit;
        }

        allocatedCashCost = FinancialPrecision.RoundAmount(allocatedCashCost);
        mwaConsumedCost = FinancialPrecision.RoundAmount(mwaConsumedCost);
        var actualCashCost = FinancialPrecision.RoundAmount(allocatedCashCost + mwaConsumedCost);

        // التزامات غير مسدَّدة بعد (فرق التوقيت ضمن الجسر)
        var unpaid = 0m;
        foreach (var group in landed.GroupBy(c => c.SourceDocumentId))
        {
            var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == group.Key);
            if (document is null || document.FunctionalAmount == 0)
            {
                continue;
            }

            var carShare = group.Sum(c => c.FunctionalAmount) / document.FunctionalAmount;
            var paid = _db.Set<PaymentApplications>()
                .Where(a => a.TargetDocumentId == group.Key
                    && _db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
                .Select(a => (decimal?)a.AppliedFunctional)
                .Sum() ?? 0;
            unpaid += (document.FunctionalAmount - paid) * carShare;
        }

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
            actualCashCost,
            FinancialPrecision.RoundAmount(actualCashCost - landedCost),
            allocatedCashCost,
            mwaConsumedCost,
            FinancialPrecision.RoundAmount(unpaid),
            components));
    }
}
