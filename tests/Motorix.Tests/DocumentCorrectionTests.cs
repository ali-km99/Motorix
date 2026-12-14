using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Tests;

/// <summary>
/// دورة التصحيح (SC-36/37 + 07 §6): مستند مرحّل غير قابل للتعديل/الحذف،
/// العكس يُبقي التاريخ ظاهراً بصفر صافٍ، لا عكس مرتين، البديل يعيد التطبيق، ومنع التكرار.
/// </summary>
public class DocumentCorrectionTests
{
    [Fact]
    public async Task Sc36_PostedRecords_Immutable_DraftDeletable()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var doc = await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 1000m, 1m, null, null));

        // تعديل مستند مرحّل → مرفوض (BR-R1)
        var stored = fx.Db.Set<FinancialDocuments>().First(d => d.Id == doc.Id);
        stored.OriginalAmount = 9999m;
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Db.SaveChangesAsync());
        fx.Db.ChangeTracker.Clear();

        // حذف حركة → مرفوض
        var entry = fx.Db.Set<CashboxEntries>().Single(e => e.DocumentId == doc.Id);
        fx.Db.Remove(entry);
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Db.SaveChangesAsync());
        fx.Db.ChangeTracker.Clear();

        // حذف حركة قيد → مرفوض
        var line = fx.Db.Set<JournalLines>().First();
        fx.Db.Remove(line);
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Db.SaveChangesAsync());
        fx.Db.ChangeTracker.Clear();

        // مسودة قابلة للحذف الكامل (07 §6.1)
        var draft = await fx.Documents.CreateDraftAsync(new FinancialDocuments
        {
            DocType = (int)DocType.ManualJournal,
            DocDate = DateTime.UtcNow,
            CurrencyCode = "LYD",
            OriginalAmount = 10m,
            RecognitionRate = 1m,
            FunctionalAmount = 10m,
        });
        fx.Db.Remove(fx.Db.Set<FinancialDocuments>().First(d => d.Id == draft.Id));
        await fx.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task Sc37_IdempotentReplay_SameResult_NoDuplicateEffects()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 500m, 1m, null, null));
        var request = new CashEntryRequest((int)CashboxEntryDirection.In, 100m, 1m, fx.AccountId("6000"), null, "idem");
        var hash = fx.Idempotency.HashRequest(request);

        var first = await fx.Idempotency.ExecuteAsync("key-1", "POST /entries", hash, ct => fx.Cashboxes.CreateEntryAsync(box.Id, request, ct));
        var replay = await fx.Idempotency.ExecuteAsync("key-1", "POST /entries", hash, ct => fx.Cashboxes.CreateEntryAsync(box.Id, request, ct));

        Assert.Equal(first.Id, replay.Id);
        Assert.Equal(1, fx.Db.Set<FinancialDocuments>().Count(d => d.DocType == (int)DocType.ManualJournal));
        Assert.Single(fx.Db.Set<IdempotencyKeys>().ToList());

        // نفس المفتاح بطلب مختلف → تعارض
        var other = request with { Amount = 200m };
        var ex = await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Idempotency.ExecuteAsync("key-1", "POST /entries", fx.Idempotency.HashRequest(other), ct => fx.Cashboxes.CreateEntryAsync(box.Id, other, ct)));
        Assert.Equal(HttpStatus.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task Reverse_KeepsHistory_CounterEntries_NoDoubleReverse()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Safe USD", "USD");
        var doc = await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 1000m, 4.5m, null, null));

        var reversal = await fx.Documents.ReverseAsync(doc.Id, "mistake");

        // الأصل ظاهر بحالة Reversed + البديل/العكس مرتبط
        var original = fx.Db.Set<FinancialDocuments>().First(d => d.Id == doc.Id);
        Assert.Equal((int)DocumentStatus.Reversed, original.Status);
        Assert.Equal("mistake", original.CorrectionReason);
        Assert.Equal(reversal.Id, fx.Db.Set<FinancialDocuments>().First(d => d.Id == reversal.Id).Id);

        // صفر صافٍ: حركة معاكسة مرئية مرتبطة بالأصل (لا حذف)
        var entries = fx.Db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id).ToList();
        var originalEntry = entries.Single(e => e.DocumentId == doc.Id);
        var counterEntry = entries.Single(e => e.DocumentId == reversal.Id);
        Assert.Equal(2, entries.Count);
        Assert.Equal(0m, entries.Sum(e => e.Direction == (int)CashboxEntryDirection.In ? e.Amount : -e.Amount));
        Assert.Equal(originalEntry.Id, counterEntry.CounterEntryId);
        Assert.Equal((int)CashboxEntryDirection.Out, counterEntry.Direction);

        // قيد عكس مرتبط بالقيد الأصلي (IsReversal)
        var reversalJournal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == reversal.Id);
        Assert.True(reversalJournal.IsReversal);
        Assert.NotNull(reversalJournal.ReversalOfEntryId);

        // لا عكس مرتين
        var ex = await Assert.ThrowsAnyAsync<AppException>(() => fx.Documents.ReverseAsync(doc.Id, "again"));
        Assert.Equal(HttpStatus.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task Replace_ReappliesEffects_AndLinksBack()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var doc = await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 1000m, 1m, null, null));

        var replacement = await fx.Documents.ReplaceAsync(doc.Id, "wrong rate");

        var original = fx.Db.Set<FinancialDocuments>().First(d => d.Id == doc.Id);
        Assert.Equal((int)DocumentStatus.Reversed, original.Status);
        Assert.Equal(replacement.Id, original.ReplacedById);

        var storedReplacement = fx.Db.Set<FinancialDocuments>().First(d => d.Id == replacement.Id);
        Assert.Equal((int)DocumentStatus.Posted, storedReplacement.Status);
        Assert.Equal((int)DocType.OpeningBalance, storedReplacement.DocType);

        // البديل يعيد التطبيق: الرصيد صافي كما بعد الأصل + اللوت/MWA محفوظان على البديل
        var balance = await fx.Cashboxes.GetBalanceAsync(box.Id, null);
        Assert.Equal(1000m, balance.Balance);

        var lots = await fx.Cashboxes.GetLotsAsync(box.Id);
        Assert.Equal(1000m, lots.ActiveUnits);
        Assert.Equal(1m, lots.MwaBookRate);
    }
}
