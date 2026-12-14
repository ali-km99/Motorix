using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Tests;

/// <summary>
/// نواة الخزينة (docs/08 §4 — SC-01/02/03/04/26/29 + OD-4): عملات متعددة، رصيد افتتاحي،
/// قبض/صرف/تحويل، توازن العروض، رفض التحويل العابر للعملات، وآلية MWA بعكس اللوتات.
/// </summary>
public class TreasuryCoreTests
{
    [Fact]
    public async Task Sc01_MultiCurrencyCashboxes_SameTenant_AndCurrencyImmutable()
    {
        var fx = new FinanceTestServices();
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var usd = await fx.CreateCashboxAsync("Safe USD", "USD");
        var krw = await fx.CreateCashboxAsync("KRW 1", "KRW");

        Assert.Equal("LYD", lyd.CurrencyCode);
        Assert.Equal("USD", usd.CurrencyCode);
        Assert.Equal("KRW", krw.CurrencyCode);

        var renamed = await fx.Cashboxes.UpdateAsync(usd.Id, new UpdateCashboxRequest("Safe USD v2", null));
        Assert.Equal("USD", renamed.CurrencyCode);
        Assert.Equal("Safe USD v2", renamed.Name);
    }

    [Fact]
    public async Task Sc02_TwoCashboxes_SameCurrency_Allowed()
    {
        var fx = new FinanceTestServices();
        var first = await fx.CreateCashboxAsync("KRW 1", "KRW");
        var second = await fx.CreateCashboxAsync("KRW 2", "KRW");

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.CurrencyCode, second.CurrencyCode);
    }

    [Fact]
    public async Task Sc03_OpeningBalance_CreatesDocEntryLot_AndJournal()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Safe USD", "USD");

        var doc = await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 1000m, 4.5m, null, "initial"));

        var stored = fx.Db.Set<FinancialDocuments>().Single(d => d.Id == doc.Id);
        Assert.Equal((int)DocumentStatus.Posted, stored.Status);
        Assert.Equal((int)DocType.OpeningBalance, stored.DocType);
        Assert.Equal(4500m, stored.FunctionalAmount);

        var entry = fx.Db.Set<CashboxEntries>().Single(e => e.DocumentId == doc.Id);
        Assert.Equal((int)CashboxEntryDirection.In, entry.Direction);
        Assert.Equal(1000m, entry.Amount);

        var lot = fx.Db.Set<CurrencyLots>().Single(l => l.SourceDocumentId == doc.Id);
        Assert.Equal(1000m, lot.UnitsReceived);
        Assert.Equal(4.5m, lot.EffectiveRate);
        Assert.Equal(4500m, lot.BookCostFunctional);

        // قيد متوازن: Dr النقد / Cr حقوق الملكية (07 §12)
        var journalEntry = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == doc.Id);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journalEntry.Id).ToList();
        Assert.Equal(2, lines.Count);
        var debitLine = lines.Single(l => l.Debit > 0);
        var creditLine = lines.Single(l => l.Credit > 0);
        Assert.Equal(fx.AccountId("1000"), debitLine.AccountId);
        Assert.Equal(4500m, debitLine.Debit);
        Assert.Equal(1000m, debitLine.OriginalAmount);
        Assert.Equal(box.Id, debitLine.CashboxId);
        Assert.Equal(fx.AccountId("3000"), creditLine.AccountId);
        Assert.Equal(4500m, creditLine.Credit);

        var balance = await fx.Cashboxes.GetBalanceAsync(box.Id, null);
        Assert.Equal(1000m, balance.Balance);
    }

    [Fact]
    public async Task Sc03_FunctionalCashbox_RejectsRateOtherThanOne()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");

        var ex = await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 1000m, 1.5m, null, null)));
        Assert.Equal(HttpStatus.BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task Sc04_ReceivePayTransfer_EntriesLinked_NoProfitOnTransfer()
    {
        var fx = new FinanceTestServices();
        var source = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var dest = await fx.CreateCashboxAsync("Bank LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(source.Id, 1000m, 1m, null, null));

        await fx.Cashboxes.CreateEntryAsync(source.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 500m, 1m, fx.AccountId("6000"), null, "receive"));
        await fx.Cashboxes.CreateEntryAsync(source.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 200m, null, fx.AccountId("6000"), null, "pay"));
        await fx.Cashboxes.TransferAsync(new TransferRequest(source.Id, dest.Id, 300m, null, "move"));

        var sourceBalance = await fx.Cashboxes.GetBalanceAsync(source.Id, null);
        var destBalance = await fx.Cashboxes.GetBalanceAsync(dest.Id, null);
        Assert.Equal(1000m, sourceBalance.Balance);
        Assert.Equal(300m, destBalance.Balance);

        // التحويل: حركتان مترابطتان CounterEntryId متبادل + SequenceNo تصاعدي لكل خزينة
        var outEntry = fx.Db.Set<CashboxEntries>().Single(e => e.CashboxId == source.Id && e.Direction == (int)CashboxEntryDirection.Out && e.Amount == 300m);
        var inEntry = fx.Db.Set<CashboxEntries>().Single(e => e.CashboxId == dest.Id && e.Direction == (int)CashboxEntryDirection.In);
        Assert.Equal(inEntry.Id, outEntry.CounterEntryId);
        Assert.Equal(outEntry.Id, inEntry.CounterEntryId);
        Assert.True(outEntry.SequenceNo > 0);
        Assert.True(inEntry.SequenceNo > 0);

        var sourceSequences = fx.Db.Set<CashboxEntries>().Where(e => e.CashboxId == source.Id).OrderBy(e => e.SequenceNo).Select(e => e.SequenceNo).ToList();
        Assert.Equal(sourceSequences.OrderBy(s => s).ToList(), sourceSequences);
        Assert.Equal(sourceSequences.Count, sourceSequences.Distinct().Count());

        // قيد التحويل: حساب النقد فقط (لا ربح ولا خسارة — SC-04)
        var transferDoc = fx.Db.Set<FinancialDocuments>().Single(d => d.DocType == (int)DocType.Transfer);
        var journalEntry = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == transferDoc.Id);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journalEntry.Id).ToList();
        Assert.All(lines, l => Assert.Equal(fx.AccountId("1000"), l.AccountId));
        Assert.Equal(300m, lines.Sum(l => l.Debit));
        Assert.Equal(300m, lines.Sum(l => l.Credit));
    }

    [Fact]
    public async Task Sc26_DerivedBalance_EqualsCached_AndSumOfEntries()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 900m, 1m, null, null));
        await fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 250m, 1m, fx.AccountId("6000"), null, null));
        await fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 120m, null, fx.AccountId("6000"), null, null));

        var balance = await fx.Cashboxes.GetBalanceAsync(box.Id, null);
        var entries = fx.Db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id).ToList();
        var expected = entries.Where(e => e.Direction == (int)CashboxEntryDirection.In).Sum(e => e.Amount)
            - entries.Where(e => e.Direction == (int)CashboxEntryDirection.Out).Sum(e => e.Amount);

        Assert.Equal(expected, balance.Balance);
        Assert.Equal(balance.CachedBalance, balance.Balance);
    }

    [Fact]
    public async Task Sc29_CrossCurrencyTransfer_Rejected_NoEffects()
    {
        var fx = new FinanceTestServices();
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var usd = await fx.CreateCashboxAsync("Safe USD", "USD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(lyd.Id, 500m, 1m, null, null));
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(usd.Id, 100m, 4.5m, null, null));
        var entriesBefore = fx.Db.Set<CashboxEntries>().Count();

        await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Cashboxes.TransferAsync(new TransferRequest(lyd.Id, usd.Id, 50m, null, null)));

        Assert.Equal(entriesBefore, fx.Db.Set<CashboxEntries>().Count());
    }

    [Fact]
    public async Task Od4_MwaOutflow_AndReversalExcludesLots()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Safe USD", "USD");

        // واردان: 100 @4.50 + 50 @4.60 → MWA = 680/150 = 4.53333333
        var firstDoc = await fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 100m, 4.5m, fx.AccountId("6000"), null, "lot 1"));
        await fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 50m, 4.6m, fx.AccountId("6000"), null, "lot 2"));

        var lots = await fx.Cashboxes.GetLotsAsync(box.Id);
        Assert.Equal(4.53333333m, lots.MwaBookRate);
        Assert.Equal(150m, lots.ActiveUnits);

        // منصرف 60 بقيمة MWA الدفترية = 60 × 4.53333333 = 272.0000 (07 §10)
        var outDoc = await fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 60m, null, fx.AccountId("6000"), null, null));
        var outJournal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == outDoc.Id);
        var creditLine = fx.Db.Set<JournalLines>().Single(l => l.EntryId == outJournal.Id && l.Credit > 0);
        Assert.Equal(272m, creditLine.Credit);

        // عكس اللوت الأول → خارج MWA: 230/50 = 4.60
        await fx.Documents.ReverseAsync(firstDoc.Id, "correction");
        var lotsAfter = await fx.Cashboxes.GetLotsAsync(box.Id);
        Assert.Equal(4.6m, lotsAfter.MwaBookRate);
        Assert.Equal(50m, lotsAfter.ActiveUnits);

        // العكس لا يحذف التاريخ: اللوت الأصلي ظاهر مع علامة المصدر المُعكس (لا حذف ولا لوت سالب)
        Assert.Equal(2, lotsAfter.Lots.Count);
        Assert.Contains(lotsAfter.Lots, l => l.SourceReversed && l.UnitsReceived == 100m);
    }
}
