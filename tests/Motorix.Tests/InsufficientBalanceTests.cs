using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Dtos;

namespace Motorix.Tests;

/// <summary>قرار 2 (ملحق 9): لا overdraft — التحقق داخل المعاملة وآمن ضد التزامن.</summary>
public class InsufficientBalanceTests
{
    [Fact]
    public async Task Outflow_AboveBalance_Rejected_NoEffects()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 100m, 1m, null, null));
        var entriesBefore = fx.Db.Set<Motorix.Modules.Finance.Entities.CashboxEntries>().Count();

        var ex = await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 150m, null, fx.AccountId("6000"), null, null)));

        Assert.Equal(ErrorCodes.InsufficientBalance, ex.Code);
        Assert.Equal(HttpStatus.BadRequest, ex.StatusCode);
        Assert.Equal(entriesBefore, fx.Db.Set<Motorix.Modules.Finance.Entities.CashboxEntries>().Count());
    }

    [Fact]
    public async Task Transfer_AboveBalance_Rejected_NoEffects()
    {
        var fx = new FinanceTestServices();
        var source = await fx.CreateCashboxAsync("Main LYD", "LYD");
        var dest = await fx.CreateCashboxAsync("Bank LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(source.Id, 100m, 1m, null, null));
        var entriesBefore = fx.Db.Set<Motorix.Modules.Finance.Entities.CashboxEntries>().Count();

        var ex = await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Cashboxes.TransferAsync(new TransferRequest(source.Id, dest.Id, 101m, null, null)));

        Assert.Equal(ErrorCodes.InsufficientBalance, ex.Code);
        Assert.Equal(entriesBefore, fx.Db.Set<Motorix.Modules.Finance.Entities.CashboxEntries>().Count());
    }

    [Fact]
    public async Task Outflow_ExactBalance_Allowed()
    {
        var fx = new FinanceTestServices();
        var box = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await fx.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box.Id, 100m, 1m, null, null));

        await fx.Cashboxes.CreateEntryAsync(box.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 100m, null, fx.AccountId("6000"), null, null));

        var balance = await fx.Cashboxes.GetBalanceAsync(box.Id, null);
        Assert.Equal(0m, balance.Balance);
    }

    [Fact]
    public async Task ConcurrentOutflows_ExactlyOneSucceeds()
    {
        var store = "overdraft-" + Guid.NewGuid().ToString("N");
        var fx1 = new FinanceTestServices(userId: 12345, sharedStoreName: store);
        var fx2 = new FinanceTestServices(userId: 12346, sharedStoreName: store);

        var box1 = await fx1.CreateCashboxAsync("Main LYD", "LYD");
        await fx1.Cashboxes.CreateOpeningBalanceAsync(new OpeningBalanceRequest(box1.Id, 100m, 1m, null, null));

        // عمليتان متزامنتان كل واحدة 60 — الرصيد يكفي لواحدة فقط
        var task1 = Task.Run(() => fx1.Cashboxes.CreateEntryAsync(box1.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 60m, null, fx1.AccountId("6000"), null, null)));
        var task2 = Task.Run(() => fx2.Cashboxes.CreateEntryAsync(box1.Id, new CashEntryRequest((int)CashboxEntryDirection.Out, 60m, null, fx2.AccountId("6000"), null, null)));

        var results = await Task.WhenAll(
            task1.ContinueWith(t => t.IsFaulted ? t.Exception!.GetBaseException() : null),
            task2.ContinueWith(t => t.IsFaulted ? t.Exception!.GetBaseException() : null));

        var failures = results.OfType<Exception>().ToList();
        Assert.Single(failures);
        var failure = Assert.IsType<AppException>(failures[0]);
        Assert.Equal(ErrorCodes.InsufficientBalance, failure.Code);
    }
}
