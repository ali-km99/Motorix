using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Dtos;

namespace Motorix.Tests;

/// <summary>
/// الفترات المحاسبية (SC-48 + BR-P1/P2): إنشاء تلقائي، رفض الترحيل في فترة مغلقة،
/// وعدم الإغلاق المزدوج — كلاهما 409.
/// </summary>
public class PeriodClosingTests
{
    [Fact]
    public async Task AutoCreates_OpenPeriod_OnFirstPosting()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");

        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 100m, 1m, null, null));

        var periods = await fx.Periods.ListAsync();
        var period = Assert.Single(periods);
        Assert.Equal(DateTime.UtcNow.ToString("yyyy-MM"), period.PeriodKey);
        Assert.Equal(0, period.Status);
    }

    [Fact]
    public async Task Sc48_RejectsPosting_InClosedPeriod_AndNoDoubleClose()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 100m, 1m, null, null));

        var period = (await fx.Periods.ListAsync()).Single();
        await fx.Periods.CloseAsync(period.PeriodKey);

        // الترحيل في فترة مغلقة → 409 (BR-P1)
        var ex = await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest(1, 50m, 1m, fx.AccountId("6000"), null, null)));
        Assert.Equal(ErrorCodes.PeriodClosed, ex.Code);
        Assert.Equal(HttpStatus.Conflict, ex.StatusCode);

        // الإغلاق المزدوج → 409 (BR-P2)
        var closeEx = await Assert.ThrowsAnyAsync<AppException>(() => fx.Periods.CloseAsync(period.PeriodKey));
        Assert.Equal(HttpStatus.Conflict, closeEx.StatusCode);
    }

    [Fact]
    public async Task Close_SetsClosedAtAndCloser()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 100m, 1m, null, null));

        var period = (await fx.Periods.ListAsync()).Single();
        await fx.Periods.CloseAsync(period.PeriodKey);

        var stored = fx.Db.Set<Motorix.Modules.Finance.Entities.AccountingPeriods>().Single();
        Assert.Equal(1, stored.Status);
        Assert.NotNull(stored.ClosedAt);
        Assert.Equal(12345L, stored.ClosedByUserId);
    }
}
