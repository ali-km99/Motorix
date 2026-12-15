using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Costs;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Payments;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Tests;

/// <summary>
/// التكاليف والتوزيع ⭐ (docs/08 §4 — SC-12..17/27/28/35 + OD-4):
/// سبع طرق توزيع، صفر مسموح، المجموع = المستند بالعملتين، أكبر باقٍ 4dp،
/// تعديل بعد الترحيل بدلتا صفراً وصفر حركات خزينة، والتقرير المزدوج للسيارة.
/// </summary>
public class CostAllocationTests
{
    private static (ICostDocumentService Costs, ICostAdjustmentService Adjustments, ICarCostService CarCosts, IPaymentService Payments) CreateServices(FinanceTestServices fx)
    {
        var clock = new SystemClock();
        var numbering = new DocumentNumberingService(fx.Db);
        var journals = new JournalBuilder(fx.Db, clock, numbering);
        ICostDocumentService costs = new CostDocumentService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeCurrencyValidator(), new FakeTenantProfile("LYD"), fx.Periods, journals, numbering, fx.Documents);
        ICostAdjustmentService adjustments = new CostAdjustmentService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, fx.Periods, journals, numbering);
        ICarCostService carCosts = new CarCostService(fx.Db);
        IPaymentService payments = new PaymentService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeTenantProfile("LYD"), new FakeCurrencyValidator(), journals, numbering, fx.Documents);
        return (costs, adjustments, carCosts, payments);
    }

    private static long NewCar(FinanceTestServices fx, string slug)
    {
        var car = new Cars
        {
            TenantId = 1,
            StatusId = 1,
            Brand = "Kia",
            Model = "Sportage",
            Year = 2024,
            Slug = slug,
            ListingStatus = 1,
        };
        fx.Db.Add(car);
        fx.Db.SaveChanges();
        return car.Id;
    }

    private static async Task FundAsync(FinanceTestServices fx, long cashboxId, decimal amount, decimal rate) =>
        await fx.Cashboxes.CreateEntryAsync(
            cashboxId,
            new CashEntryRequest((int)CashboxEntryDirection.In, amount, rate, fx.AccountId("3000"), null, null));

    private static async Task<long> NewSupplierAsync(FinanceTestServices fx, ISupplierService suppliers) =>
        (await suppliers.CreateAsync(new CreateSupplierRequest("Hanjin Shipping", "KR", "USD", null, null, null, null))).Id;

    [Fact]
    public async Task Sc12_ContainerShipping_ThreeCars_AllocatesAndPosts()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var carC = NewCar(fx, "kia-c");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            0, 1, supplierId, null, "USD", 3000m, null, null, 3m, "container 1"));
        Assert.Equal(9000m, draft.FunctionalAmount);

        var allocated = await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0,
            new[]
            {
                new CostAllocationSpec(carA, 1500m, null, null, null),
                new CostAllocationSpec(carB, 1000m, null, null, null),
                new CostAllocationSpec(carC, 500m, null, null, null),
            }));
        Assert.Equal(3, allocated.Allocations.Count);

        var posted = await costs.PostAsync(draft.DocumentId);
        Assert.Equal((int)DocumentStatus.Posted, posted.Status);

        var components = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList();
        Assert.Equal(3, components.Count);
        Assert.All(components, c => Assert.Equal(1, c.ComponentClass));
        Assert.All(components, c => Assert.Equal("USD", c.CurrencyCode));
        Assert.Equal(4500m, components.Single(c => c.CarId == carA).FunctionalAmount);
        Assert.Equal(3000m, components.Single(c => c.CarId == carB).FunctionalAmount);
        Assert.Equal(1500m, components.Single(c => c.CarId == carC).FunctionalAmount);

        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(9000m, lines.Single(l => l.AccountId == fx.AccountId("2000")).Credit);
        Assert.Equal(9000m, lines.Where(l => l.AccountId == fx.AccountId("1200")).Sum(l => l.Debit));
        Assert.Empty(fx.Db.Set<CashboxEntries>().Where(e => e.DocumentId == draft.DocumentId).ToList());
    }

    [Fact]
    public async Task Sc13_ManualAllocation_ZeroAllowed()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var carC = NewCar(fx, "kia-c");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            1, 1, supplierId, null, "LYD", 3000m, null, null, null, "customs"));
        await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0,
            new[]
            {
                new CostAllocationSpec(carA, 2000m, null, null, null),
                new CostAllocationSpec(carB, 1000m, null, null, null),
                new CostAllocationSpec(carC, 0m, null, null, "no share"),
            }));
        await costs.PostAsync(draft.DocumentId);

        // صفر مسموح: صف C موجود بلا مكوّن تكلفة
        Assert.Equal(3, fx.Db.Set<CostAllocations>().Count(a => a.CostDocumentId == draft.DocumentId));
        var components = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList();
        Assert.Equal(2, components.Count);
        Assert.DoesNotContain(components, c => c.CarId == carC);
    }

    [Fact]
    public async Task Sc14_ByPurchaseValue_SplitsByPurchaseBase()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(fx, suppliers);
        AddPurchaseBase(fx, carA, 2000m);
        AddPurchaseBase(fx, carB, 1000m);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            3, 1, supplierId, null, "LYD", 300m, null, null, null, "internal transport"));
        var allocated = await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            2,
            new[]
            {
                new CostAllocationSpec(carA, null, null, null, null),
                new CostAllocationSpec(carB, null, null, null, null),
            }));

        Assert.Equal(200m, allocated.Allocations.Single(a => a.CarId == carA).OriginalAmount);
        Assert.Equal(100m, allocated.Allocations.Single(a => a.CarId == carB).OriginalAmount);
    }

    [Fact]
    public async Task Sc15_AllocationAdjustment_Redistributes_ObligationUntouched()
    {
        var fx = new FinanceTestServices();
        var (costs, adjustments, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            4, 1, supplierId, null, "LYD", 300m, null, null, null, "port fees"));
        await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0,
            new[]
            {
                new CostAllocationSpec(carA, 200m, null, null, null),
                new CostAllocationSpec(carB, 100m, null, null, null),
            }));
        await costs.PostAsync(draft.DocumentId);
        var originalJournalLines = fx.Db.Set<JournalLines>().Count(l => l.EntryId == fx.Db.Set<JournalEntries>().First(j => j.DocumentId == draft.DocumentId).Id);

        var adjustment = await adjustments.CreateAsync(new CreateAllocationAdjustmentRequest(
            draft.DocumentId,
            "wrong split",
            new[]
            {
                new AllocationAdjustmentSpec(carA, -50m, -50m, null),
                new AllocationAdjustmentSpec(carB, 50m, 50m, null),
            }));

        Assert.Equal((int)DocumentStatus.Posted, adjustment.Status);
        Assert.Equal(50m, adjustment.OriginalAmount);

        // المكوّنات: القديمة كما هي + دلتا ± على مستند التعديل
        var originalComponents = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList();
        Assert.All(originalComponents, c => Assert.False(c.IsReversed));
        var deltaComponents = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == adjustment.DocumentId).ToList();
        Assert.Equal(2, deltaComponents.Count);
        Assert.Equal(-50m, deltaComponents.Single(c => c.CarId == carA).FunctionalAmount);
        Assert.Equal(50m, deltaComponents.Single(c => c.CarId == carB).FunctionalAmount);

        // المستند الأصلي والتزامه لا يتأثران (07 §6.3)
        Assert.Equal(originalJournalLines, fx.Db.Set<JournalLines>().Count(l => l.EntryId == fx.Db.Set<JournalEntries>().First(j => j.DocumentId == draft.DocumentId).Id));
        Assert.Equal((int)DocumentStatus.Posted, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == draft.DocumentId).Status);
    }

    [Fact]
    public async Task Sc28_AllocationAdjustment_GeneratesZeroCashMovements()
    {
        var fx = new FinanceTestServices();
        var (costs, adjustments, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            5, 1, supplierId, null, "LYD", 600m, null, null, null, "inspection"));
        await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0,
            new[]
            {
                new CostAllocationSpec(carA, 400m, null, null, null),
                new CostAllocationSpec(carB, 200m, null, null, null),
            }));
        await costs.PostAsync(draft.DocumentId);
        var entriesBefore = fx.Db.Set<CashboxEntries>().Count();

        await adjustments.CreateAsync(new CreateAllocationAdjustmentRequest(
            draft.DocumentId,
            "rebalance",
            new[]
            {
                new AllocationAdjustmentSpec(carA, -100m, -100m, null),
                new AllocationAdjustmentSpec(carB, 100m, 100m, null),
            }));

        // SC-28: صفر حركات خزينة
        Assert.Equal(entriesBefore, fx.Db.Set<CashboxEntries>().Count());

        // دلتا غير صفراة بالعملتين مرفوضة
        await Assert.ThrowsAsync<AppValidationException>(() => adjustments.CreateAsync(new CreateAllocationAdjustmentRequest(
            draft.DocumentId,
            "bad",
            new[]
            {
                new AllocationAdjustmentSpec(carA, -100m, -100m, null),
                new AllocationAdjustmentSpec(carB, 120m, 100m, null),
            })));
    }

    [Fact]
    public async Task Sc16_LateCost_AddsNewComponentsOnly()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var first = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            0, 1, supplierId, null, "LYD", 500m, null, null, null, "shipping"));
        await costs.UpdateAllocationsAsync(first.DocumentId, new UpdateCostAllocationsRequest(
            0, new[] { new CostAllocationSpec(carA, 500m, null, null, null) }));
        await costs.PostAsync(first.DocumentId);
        var before = fx.Db.Set<VehicleCostComponents>().Count(c => c.CarId == carA);

        var second = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            6, 1, supplierId, null, "LYD", 200m, DateTime.UtcNow.AddMonths(1), null, null, "late insurance"));
        await costs.UpdateAllocationsAsync(second.DocumentId, new UpdateCostAllocationsRequest(
            0, new[] { new CostAllocationSpec(carA, 200m, null, null, null) }));
        await costs.PostAsync(second.DocumentId);

        // تكلفة متأخرة = مكوّنات جديدة فقط — لا يلمس السابقة (07 §5.3-6)
        Assert.Equal(before + 1, fx.Db.Set<VehicleCostComponents>().Count(c => c.CarId == carA));
        Assert.Equal(500m, fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == first.DocumentId).FunctionalAmount);
    }

    [Fact]
    public async Task Sc17_ForeignCurrencyCost_ComponentsCarryBothCurrencies()
    {
        var fx = new FinanceTestServices();
        var (costs, _, carCosts, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            6, 1, supplierId, null, "USD", 100m, null, null, 4.5m, "insurance for KRW car"));
        await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0, new[] { new CostAllocationSpec(carA, 100m, null, null, null) }));
        await costs.PostAsync(draft.DocumentId);

        var component = fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == draft.DocumentId);
        Assert.Equal("USD", component.CurrencyCode);
        Assert.Equal(100m, component.OriginalAmount);
        Assert.Equal(450m, component.FunctionalAmount);

        var report = await carCosts.GetCostAsync(carA);
        Assert.Equal(450m, report.LandedCost);
    }

    [Fact]
    public async Task Sc27_AllocationTotalMustMatch_DocumentInBothCurrencies()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            2, 1, supplierId, null, "LYD", 100m, null, null, null, "clearance"));

        // مجموع يدوي ≠ مبلغ المستند = 400
        await Assert.ThrowsAsync<AppValidationException>(() => costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0,
            new[]
            {
                new CostAllocationSpec(carA, 60m, null, null, null),
                new CostAllocationSpec(carB, 30m, null, null, null),
            })));

        // نسب لا تساوي 1 = 400
        await Assert.ThrowsAsync<AppValidationException>(() => costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            6,
            new[]
            {
                new CostAllocationSpec(carA, null, null, 0.6m, null),
                new CostAllocationSpec(carB, null, null, 0.2m, null),
            })));

        var ok = await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            6,
            new[]
            {
                new CostAllocationSpec(carA, null, null, 0.6m, null),
                new CostAllocationSpec(carB, null, null, 0.4m, null),
            }));
        Assert.Equal(60m, ok.Allocations.Single(a => a.CarId == carA).OriginalAmount);
        Assert.Equal(40m, ok.Allocations.Single(a => a.CarId == carB).OriginalAmount);
    }

    [Fact]
    public async Task Sc35_Equal_100_ThreeCars_LargestRemainder()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var carC = NewCar(fx, "kia-c");
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            8, 1, supplierId, null, "LYD", 100m, null, null, null, "other"));
        var allocated = await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            1,
            new[]
            {
                new CostAllocationSpec(carA, null, null, null, null),
                new CostAllocationSpec(carB, null, null, null, null),
                new CostAllocationSpec(carC, null, null, null, null),
            }));

        var amounts = allocated.Allocations.Select(a => a.OriginalAmount).OrderBy(a => a).ToList();
        Assert.Equal(new List<decimal> { 33.3333m, 33.3333m, 33.3334m }, amounts);
        Assert.Equal(100.0000m, allocated.Allocations.Sum(a => a.OriginalAmount));
        Assert.Equal(100.0000m, allocated.Allocations.Sum(a => a.FunctionalAmount));
    }

    [Fact]
    public async Task ExpenseTreatment_PostsExpense_NoComponents()
    {
        var fx = new FinanceTestServices();
        var (costs, _, _, _) = CreateServices(fx);
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var supplierId = await NewSupplierAsync(fx, suppliers);

        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            8, 0, supplierId, null, "LYD", 750m, null, null, null, "non-eligible cost"));
        await costs.PostAsync(draft.DocumentId);

        Assert.Empty(fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList());
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(750m, lines.Single(l => l.AccountId == fx.AccountId("6000")).Debit);
    }

    [Fact]
    public async Task CarCostReport_DualNumbers_WithFxBridge()
    {
        var fx = new FinanceTestServices();
        var (costs, _, carCosts, payments) = CreateServices(fx);
        var usd = await fx.CreateCashboxAsync("USD Safe", "USD");
        await FundAsync(fx, usd.Id, 200m, 4.6m);
        var carX = NewCar(fx, "kia-x");
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var supplier = await suppliers.CreateAsync(new CreateSupplierRequest("Parts Co", "LY", "LYD", null, null, null, null));
        var purchaseDocId = AddPurchaseBase(fx, carX, 1000m, supplier.Id);

        // تكلفة فورية بسعر اعتراف 4.5 بينما MWA الخزينة 4.6 — فرق محقق 20
        var draft = await costs.CreateDraftAsync(new CreateCostDocumentRequest(
            0, 1, null, usd.Id, "USD", 200m, null, null, 4.5m, "immediate shipping"));
        await costs.UpdateAllocationsAsync(draft.DocumentId, new UpdateCostAllocationsRequest(
            0, new[] { new CostAllocationSpec(carX, 200m, null, null, null) }));
        await costs.PostAsync(draft.DocumentId);

        // سداد أساس الشراء بالكامل (نقدي مُستهلَك بقيمة MWA = 1,000)
        var lyd = await fx.CreateCashboxAsync("Main Safe", "LYD");
        await FundAsync(fx, lyd.Id, 2000m, 1m);
        await payments.CreateAsync(new CreatePaymentRequest(
            supplier.Id,
            lyd.Id,
            1000m,
            new[] { new PaymentApplicationSpec(purchaseDocId, null, 1000m, 1000m, null) },
            null,
            "settle purchase"));

        var report = await carCosts.GetCostAsync(carX);
        Assert.Equal(1900m, report.LandedCost);
        Assert.Equal(20m, report.FxBridge);
        Assert.Equal(1920m, report.ActualCashCost);

        // الهوية الحتمية (SC-47): الجسر = الفرق؛ ومكوّنا النقدية يجمعان إليها
        Assert.Equal(report.ActualCashCost - report.LandedCost, report.FxBridge);
        Assert.Equal(report.ActualCashCost, report.AllocatedCashCost + report.MwaConsumedCost);
        Assert.Equal(2, report.Components.Count);
        Assert.Contains(report.Components, c => c.ComponentClass == 0);
        Assert.Contains(report.Components, c => c.ComponentClass == 1);
    }

    private static long AddPurchaseBase(FinanceTestServices fx, long carId, decimal functional, long? supplierId = null)
    {
        var document = new FinancialDocuments
        {
            TenantId = 1,
            DocType = (int)DocType.PurchaseInvoice,
            DocNumber = "PI-TEST-" + carId,
            DocDate = DateTime.UtcNow,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = "LYD",
            OriginalAmount = functional,
            RecognitionRate = 1m,
            FunctionalAmount = functional,
            SupplierId = supplierId,
            CreatedByUserId = 1,
            PostedAt = DateTime.UtcNow,
            PostedByUserId = 1,
        };
        fx.Db.Add(document);
        fx.Db.SaveChanges();
        fx.Db.Add(new VehicleCostComponents
        {
            TenantId = 1,
            CarId = carId,
            ComponentClass = 0,
            SourceDocumentId = document.Id,
            CurrencyCode = "LYD",
            OriginalAmount = functional,
            RecognitionRate = 1m,
            FunctionalAmount = functional,
            RecognizedAt = DateTime.UtcNow,
        });
        fx.Db.SaveChanges();
        return document.Id;
    }
}
