using Motorix.BuildingBlocks.Constants;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Time;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Exchanges;
using Motorix.Modules.Finance.Journals;

namespace Motorix.Tests;

/// <summary>
/// الصرافة ⭐ (docs/08 §4 — SC-05/06/07/08/10/31/32/49 + OD-1/OD-4):
/// صرف بسعر فعلي محسوب، لوت بقيمة المدفوع فقط، عمولة بثلاث طرق دفع،
/// تأرييس استثنائي بمكوّن واحد، منع الازدواج، والتخصيصات تتبّع بلا تكلفة.
/// </summary>
public class ExchangeDealTests
{
    private static ExchangeDealService CreateService(FinanceTestServices fx)
    {
        var clock = new SystemClock();
        var numbering = new DocumentNumberingService(fx.Db);
        var journals = new JournalBuilder(fx.Db, clock, numbering);
        return new ExchangeDealService(
            fx.Db,
            clock,
            fx.Tenant,
            fx.CurrentUser,
            new FakeCurrencyValidator(),
            new FakeTenantProfile("LYD"),
            fx.Periods,
            journals,
            numbering,
            fx.Documents);
    }

    private static async Task FundAsync(FinanceTestServices fx, long cashboxId, decimal amount, decimal rate) =>
        await fx.Cashboxes.CreateEntryAsync(
            cashboxId,
            new CashEntryRequest((int)CashboxEntryDirection.In, amount, rate, fx.AccountId("3000"), null, null));

    private static CreateExchangeDealRequest Deal(long paidId, long receivedId, decimal paid, decimal received) =>
        new(paidId, receivedId, paid, received, null, null, null, "Kim Exchange", null, null, null);

    [Fact]
    public async Task Sc05_BasicSwap_EntriesLotAndJournal_Balanced_NoFxPnl_UniqueDocNumbers()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 20000m, 1m);
        var service = CreateService(fx);

        var first = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m));
        var second = await service.CreateAsync(Deal(paid.Id, received.Id, 5000m, 400000m));

        // SC-05: أرقام مستندات فريدة
        Assert.NotEqual(first.DocNumber, second.DocNumber);

        var document = fx.Db.Set<FinancialDocuments>().Single(d => d.Id == first.DocumentId);
        Assert.Equal((int)DocType.ExchangeDeal, document.DocType);
        Assert.Equal((int)DocumentStatus.Posted, document.Status);
        Assert.Equal(10000m, document.OriginalAmount);

        // الحركات: مخرج 10,000 LYD ووارد 1,000,000 KRW
        var entries = fx.Db.Set<CashboxEntries>().Where(e => e.DocumentId == first.DocumentId).ToList();
        var outflow = Assert.Single(entries, e => e.Direction == (int)CashboxEntryDirection.Out);
        Assert.Equal(10000m, outflow.Amount);
        Assert.Equal(paid.Id, outflow.CashboxId);
        var inflow = Assert.Single(entries, e => e.Direction == (int)CashboxEntryDirection.In);
        Assert.Equal(1000000m, inflow.Amount);
        Assert.Equal(received.Id, inflow.CashboxId);

        // اللوت: سعر 0.01 وقيمة 10,000 LYD (لا عمولة)
        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == first.DocumentId);
        Assert.Equal(1000000m, lot.UnitsReceived);
        Assert.Equal(0.01m, lot.EffectiveRate);
        Assert.Equal(10000m, lot.BookCostFunctional);
        Assert.Equal(10000m, FinancialPrecision.RoundAmount(lot.UnitsReceived * lot.EffectiveRate));

        // القيد: متوازن وبحسابات النقد فقط — لا خسارة/ربح عملات أبداً
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == first.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Equal(fx.AccountId("1000"), l.AccountId));
        Assert.DoesNotContain(lines, l => l.AccountId == fx.AccountId("6200"));
    }

    [Fact]
    public async Task Sc05_IdempotentCreate_SameKey_DoesNotDuplicateDeal()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 20000m, 1m);
        var service = CreateService(fx);
        var request = Deal(paid.Id, received.Id, 10000m, 1000000m);

        var first = await fx.Idempotency.ExecuteAsync(
            "key-1", "POST /api/v1/finance/exchange-deals", "hash-1", token => service.CreateAsync(request, token), CancellationToken.None);
        var replay = await fx.Idempotency.ExecuteAsync(
            "key-1", "POST /api/v1/finance/exchange-deals", "hash-1", token => service.CreateAsync(request, token), CancellationToken.None);

        Assert.Equal(first.DocumentId, replay.DocumentId);
        Assert.Single(fx.Db.Set<FinancialDocuments>().Where(d => d.DocType == (int)DocType.ExchangeDeal).ToList());
    }

    [Fact]
    public async Task Sc05_Reversal_RestoresBalances_AndReversesLot()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m));
        await service.ReverseAsync(deal.DocumentId, "correction test");

        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == deal.DocumentId).Status);
        var paidBalance = await fx.Cashboxes.GetBalanceAsync(paid.Id, null);
        Assert.Equal(10000m, paidBalance.Balance);
        var receivedBalance = await fx.Cashboxes.GetBalanceAsync(received.Id, null);
        Assert.Equal(0m, receivedBalance.Balance);

        // اللوت معكوس المصدر — مستثنى من MWA (OD-4)
        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == deal.DocumentId);
        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == lot.SourceDocumentId).Status);
    }

    [Fact]
    public async Task Sc06_SwapValuedAtMwaOfPaidCurrency_LotHistoryIntact()
    {
        var fx = new FinanceTestServices();
        var usd = await fx.CreateCashboxAsync("USD Safe", "USD");
        var krw = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, usd.Id, 100m, 4.5m);
        await FundAsync(fx, usd.Id, 50m, 4.6m);
        var service = CreateService(fx);

        var deal = await service.CreateAsync(Deal(usd.Id, krw.Id, 150m, 2000000m));

        // قيمة اللوت = قيمة الـ150 USD بسعر MWA البالغ 4.53333333 (OD-4)
        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == deal.DocumentId);
        Assert.Equal(680.0000m, lot.BookCostFunctional);
        Assert.Equal(2000000m, lot.UnitsReceived);
        Assert.Equal(0.00034m, lot.EffectiveRate);

        // تاريخ اللوتات في خزينة USD سليم
        var usdLots = fx.Db.Set<CurrencyLots>().Where(l => l.CashboxId == usd.Id).ToList();
        Assert.Equal(2, usdLots.Count);
        Assert.Contains(usdLots, l => l.UnitsReceived == 100m && l.EffectiveRate == 4.5m);
        Assert.Contains(usdLots, l => l.UnitsReceived == 50m && l.EffectiveRate == 4.6m);
    }

    [Fact]
    public async Task Sc07_CommissionIncluded_Expense_LotExcludesCommission()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        var commission = new CommissionSpec(50m, "LYD", 0, 0, null);
        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with { Commission = commission });

        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == deal.DocumentId);
        Assert.Equal(9950m, lot.BookCostFunctional); // المدفوع مطروحاً منه المحسومة — اللوت لا يشمل العمولة
        Assert.Equal(1000000m, lot.UnitsReceived);

        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == deal.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        var expenseLine = Assert.Single(lines, l => l.AccountId == fx.AccountId("6100"));
        Assert.Equal(50m, expenseLine.Debit);
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().ToList()); // Expense لا تُنشأ منها مكوّنات

        // العمولة تُقيَّد مرة واحدة فقط
        Assert.Equal(50m, lines.Where(l => l.AccountId == fx.AccountId("6100")).Sum(l => l.Debit));
    }

    [Fact]
    public async Task Sc07_CommissionSeparate_ExtraOutflow_LotKeepsFullPaidValue()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10050m, 1m);
        var service = CreateService(fx);

        var commission = new CommissionSpec(50m, "LYD", 1, 0, null);
        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with { Commission = commission });

        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == deal.DocumentId);
        Assert.Equal(10000m, lot.BookCostFunctional); // اللوت = كامل المدفوع
        Assert.Equal(1000000m, lot.UnitsReceived);

        // خروج إضافي منفصل للعمولة
        var entries = fx.Db.Set<CashboxEntries>().Where(e => e.DocumentId == deal.DocumentId && e.Direction == (int)CashboxEntryDirection.Out).ToList();
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Amount == 10000m);
        Assert.Contains(entries, e => e.Amount == 50m);

        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == deal.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(10050m, lines.Sum(l => l.Debit));
    }

    [Fact]
    public async Task Sc07_CommissionDeductedFromReceived_NetUnitsInLot()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        var commission = new CommissionSpec(50m, "KRW", 2, 0, null);
        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with { Commission = commission });

        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == deal.DocumentId);
        Assert.Equal(999950m, lot.UnitsReceived); // 1,000,000 − 50
        Assert.Equal(9999.5m, lot.BookCostFunctional); // 10,000 − (50 × 0.01)

        var inflow = fx.Db.Set<CashboxEntries>().Single(e => e.DocumentId == deal.DocumentId && e.Direction == (int)CashboxEntryDirection.In);
        Assert.Equal(999950m, inflow.Amount);
    }

    [Fact]
    public async Task Sc08_MultipleDeals_DistinctLots_IndependentReversal()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 30000m, 1m);
        var service = CreateService(fx);

        var deal1 = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m));  // 0.01
        var deal2 = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 800000m));   // 0.0125
        var deal3 = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1200000m));  // ~0.00833333

        var lots = fx.Db.Set<CurrencyLots>().Where(l => l.SourceDocumentId == deal1.DocumentId || l.SourceDocumentId == deal2.DocumentId || l.SourceDocumentId == deal3.DocumentId).ToList();
        Assert.Equal(3, lots.Count);
        Assert.Equal(0.01m, lots.Single(l => l.SourceDocumentId == deal1.DocumentId).EffectiveRate);
        Assert.Equal(0.0125m, lots.Single(l => l.SourceDocumentId == deal2.DocumentId).EffectiveRate);
        Assert.Equal(0.00833333m, lots.Single(l => l.SourceDocumentId == deal3.DocumentId).EffectiveRate);

        // عكس الثاني فقط — اللوتات الأخرى سليمة
        await service.ReverseAsync(deal2.DocumentId, "fix rate");
        Assert.Equal((int)DocumentStatus.Posted, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == deal1.DocumentId).Status);
        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == deal2.DocumentId).Status);
        Assert.Equal((int)DocumentStatus.Posted, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == deal3.DocumentId).Status);
    }

    [Fact]
    public async Task Sc10_PartialAllocations_Tracked_SumCannotExceedReceived()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        var allocation = new ExchangeAllocationSpec(777, null, 0, 400000m, null);
        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with
        {
            Allocations = new[] { allocation },
        });

        await service.AddAllocationAsync(deal.DocumentId, new AddAllocationRequest(0, 888, null, 300000m, null));
        var view = await service.GetAsync(deal.DocumentId);
        Assert.Equal(2, view.Allocations.Count);
        Assert.Equal(700000m, view.Allocations.Sum(a => a.AllocatedReceivedUnits));
        Assert.True(view.ReceivedAmount - view.Allocations.Sum(a => a.AllocatedReceivedUnits) >= 0);

        // تخصيص يتجاوز الوحدات المستلمة مرفوض (SC-10)
        await Assert.ThrowsAsync<AppValidationException>(() =>
            service.AddAllocationAsync(deal.DocumentId, new AddAllocationRequest(0, 999, null, 400000m, null)));

        // التخصيصات لا تُنشأ أي تكلفة — تتبّع اقتصادي حصراً
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().ToList());
    }

    [Fact]
    public async Task Sc31_Capitalize_CommissionEntersCostOnce_LotExcludesIt()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        var commission = new CommissionSpec(50m, "LYD", 0, 1, "تمويل شراء سيارتين");
        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with
        {
            Commission = commission,
            Allocations = new[] { new ExchangeAllocationSpec(777, null, 0, 600000m, null), new ExchangeAllocationSpec(778, null, 0, 400000m, null) },
        });

        // OD-1: مكوّن CapitalizedCommission واحد لكل سيارة — توزيع أكبر باقٍ
        var components = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == deal.DocumentId).ToList();
        Assert.Equal(2, components.Count);
        Assert.All(components, c => Assert.Equal(3, c.ComponentClass));
        Assert.Equal(50m, components.Sum(c => c.FunctionalAmount)); // مرة واحدة — لا ازدواج
        Assert.Equal(30m, components.Single(c => c.CarId == 777).FunctionalAmount);
        Assert.Equal(20m, components.Single(c => c.CarId == 778).FunctionalAmount);

        // اللوت يحمل المدفوع مطروحاً منه العمولة — العمولة لا تدخله أبداً
        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == deal.DocumentId);
        Assert.Equal(9950m, lot.BookCostFunctional);

        // القيد: مكوّن المخزون لا حساب مصروفات — والعمولة مرة واحدة
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == deal.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(50m, lines.Where(l => l.AccountId == fx.AccountId("1200")).Sum(l => l.Debit));
        Assert.DoesNotContain(lines, l => l.AccountId == fx.AccountId("6100"));
    }

    [Fact]
    public async Task Sc31_LinkingExchangeToCar_Alone_CreatesNoCostComponent()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        // ربط بسيارة بدون عمولة متأريِّسة — لا يغيّر أي مكوّن تكلفة (شرط مفروض صراحة)
        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with
        {
            Allocations = new[] { new ExchangeAllocationSpec(777, null, 0, 1000000m, null) },
        });

        Assert.Single(fx.Db.Set<ExchangeDealAllocations>().Where(a => a.DealDocumentId == deal.DocumentId).ToList());
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().ToList());
    }

    [Fact]
    public async Task Sc31_Capitalize_RequiresJustificationAndCarAllocation()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        // بلا تبرير
        await Assert.ThrowsAsync<AppValidationException>(() => service.CreateAsync(
            Deal(paid.Id, received.Id, 10000m, 1000000m) with
            {
                Commission = new CommissionSpec(50m, "LYD", 0, 1, null),
                Allocations = new[] { new ExchangeAllocationSpec(777, null, 0, 1000000m, null) },
            }));

        // بلا تخصيص سيارة
        await Assert.ThrowsAsync<AppValidationException>(() => service.CreateAsync(
            Deal(paid.Id, received.Id, 10000m, 1000000m) with
            {
                Commission = new CommissionSpec(50m, "LYD", 0, 1, "استثناء معتمد"),
            }));
    }

    [Fact]
    public async Task Sc32_ReverseAfterLotConsumption_Prevented_UntouchedAllowed()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 20000m, 1m);
        var service = CreateService(fx);

        var consumed = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m));
        var untouched = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m));

        // استهلاك 600,000 من وحدات اللوت
        await fx.Cashboxes.CreateEntryAsync(received.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 600000m, 0.01m, fx.AccountId("3000"), null, "consumption"));

        // SC-32: اللوت المستهلك غير قابل للإغلاق
        var conflict = await Assert.ThrowsAsync<AppException>(() => service.ReverseAsync(consumed.DocumentId, "fix"));
        Assert.Equal(HttpStatus.Conflict, conflict.StatusCode);

        // لوت لم يُستهلك — العكس مسموح
        await service.ReverseAsync(untouched.DocumentId, "fix");
        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == untouched.DocumentId).Status);
    }

    [Fact]
    public async Task Sc49_ReferenceVsEffective_RateDifference_MemoOnly()
    {
        var fx = new FinanceTestServices();
        var paid = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var received = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, paid.Id, 10000m, 1m);
        var service = CreateService(fx);

        var deal = await service.CreateAsync(Deal(paid.Id, received.Id, 10000m, 1000000m) with { ReferenceRate = 16m });

        var details = fx.Db.Set<ExchangeDealDetails>().Single(d => d.DealDocumentId == deal.DocumentId);
        Assert.Equal(16.00000000m, details.ReferenceRate); // مذكرة فقط
        Assert.Equal(0.01m, details.EffectiveRate);         // السعر الفعلي هو المعتمد

        // فرق السعر لا يُقيَّد إطلاقاً — لا قيد ولا مكوّن
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == deal.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Equal(fx.AccountId("1000"), l.AccountId));
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().ToList());
    }
}
