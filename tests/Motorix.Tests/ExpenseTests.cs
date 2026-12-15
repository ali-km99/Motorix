using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Maintenance;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Tests;

/// <summary>
/// المصروفات التشغيلية (docs/10 §2.5 — DoD المرحلة 8): مصروف فوري/آجل + قيوده،
/// ولا يدخل LandedCost إطلاقاً.
/// </summary>
public class ExpenseTests
{
    private static (IExpenseService Expenses, ISupplierService Suppliers) CreateServices(FinanceTestServices fx)
    {
        var clock = new SystemClock();
        var numbering = new DocumentNumberingService(fx.Db);
        var journals = new JournalBuilder(fx.Db, clock, numbering);
        IExpenseService expenses = new ExpenseService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeTenantProfile("LYD"), fx.Periods, journals, numbering, fx.Documents);
        ISupplierService suppliers = new SupplierService(fx.Db, clock, fx.Tenant, new FakeCurrencyValidator());
        return (expenses, suppliers);
    }

    [Fact]
    public async Task ImmediateExpense_CashboxOutflow_NoCostComponent()
    {
        var fx = new FinanceTestServices();
        var (expenses, _) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Petty Safe", "LYD");
        await fx.Cashboxes.CreateEntryAsync(lyd.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 1000m, 1m, fx.AccountId("3000"), null, null));
        var category = await expenses.CreateCategoryAsync(new CreateExpenseCategoryRequest("Rent"));

        var draft = await expenses.CreateAsync(new CreateExpenseRequest(
            category.CategoryId, "workshop rent", null, lyd.Id, "LYD", 400m, null, null, null, null));
        var posted = await expenses.PostAsync(draft.DocumentId);
        Assert.Equal((int)DocumentStatus.Posted, posted.Status);
        Assert.Equal(400m, posted.OutstandingFunctional);

        // قيوده: Dr مصروف تشغيلي / Cr نقد — بلا مكوّن تكلفة إطلاقاً
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(400m, lines.Single(l => l.AccountId == fx.AccountId("6000")).Debit);
        Assert.Equal(400m, lines.Single(l => l.AccountId == fx.AccountId("1000")).Credit);
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList());
        Assert.Contains(fx.Db.Set<CashboxEntries>().ToList(), e => e.DocumentId == draft.DocumentId && e.Direction == (int)CashboxEntryDirection.Out);
    }

    [Fact]
    public async Task CreditExpense_ObligationAndOutstanding()
    {
        var fx = new FinanceTestServices();
        var (expenses, suppliers) = CreateServices(fx);
        var supplier = await suppliers.CreateAsync(new CreateSupplierRequest("Electric Co", "LY", "LYD", null, null, null, null));
        var category = await expenses.CreateCategoryAsync(new CreateExpenseCategoryRequest("Utilities"));

        var draft = await expenses.CreateAsync(new CreateExpenseRequest(
            category.CategoryId, "power bill", supplier.Id, null, "LYD", 250m, null, null, null, null));
        var posted = await expenses.PostAsync(draft.DocumentId);

        // آجل: Dr مصروف / Cr موردون + المتبقي = كامل المبلغ
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(250m, lines.Single(l => l.AccountId == fx.AccountId("2000")).Credit);
        Assert.Equal(250m, posted.OutstandingFunctional);

        // التصحيح: عكس يُبقي التاريخ (لا حذف)
        await expenses.ReverseAsync(draft.DocumentId, "wrong category");
        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == draft.DocumentId).Status);
    }

    [Fact]
    public async Task Category_DuplicateConflict()
    {
        var fx = new FinanceTestServices();
        var (expenses, _) = CreateServices(fx);
        await expenses.CreateCategoryAsync(new CreateExpenseCategoryRequest("Fuel"));
        var conflict = await Assert.ThrowsAsync<AppException>(() => expenses.CreateCategoryAsync(new CreateExpenseCategoryRequest("Fuel")));
        Assert.Equal(Motorix.BuildingBlocks.Api.HttpStatus.Conflict, conflict.StatusCode);
    }
}
