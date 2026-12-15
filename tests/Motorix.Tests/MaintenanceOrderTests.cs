using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Maintenance;
using Motorix.Modules.Finance.Payments;

namespace Motorix.Tests;

/// <summary>
/// الصيانة ورسملتها (docs/08 §4 — SC-19/20): رسملة تولّد مكوّن تكلفة، تشغيلي بلا مكوّن،
/// **الدفعة لا تُنشئ تكلفة مزدوجة**، وبعد البيع الرسملة مرفوضة (07 §7).
/// </summary>
public class MaintenanceOrderTests
{
    private static (IMaintenanceCenterService Centers, IMaintenanceOrderService Orders, IPaymentService Payments) CreateServices(FinanceTestServices fx)
    {
        var clock = new SystemClock();
        var numbering = new DocumentNumberingService(fx.Db);
        var journals = new JournalBuilder(fx.Db, clock, numbering);
        IMaintenanceCenterService centers = new MaintenanceCenterService(fx.Db, clock, fx.Tenant);
        IMaintenanceOrderService orders = new MaintenanceOrderService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeCurrencyValidator(), new FakeTenantProfile("LYD"), fx.Periods, journals, numbering, fx.Documents);
        IPaymentService payments = new PaymentService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeTenantProfile("LYD"), new FakeCurrencyValidator(), journals, numbering, fx.Documents);
        return (centers, orders, payments);
    }

    private static long NewCar(FinanceTestServices fx, string slug)
    {
        var car = new Motorix.Modules.Dealer.Entities.Cars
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

    private static async Task<long> NewCenterAsync(IMaintenanceCenterService centers) =>
        (await centers.CreateAsync(new CreateMaintenanceCenterRequest("Al-Najah Auto Center", null, null, null))).Id;

    /// <summary>مقبض «بعد البيع»: مستند بيع مُرحَّل + تفاصيل بيع للسيارة (المرحلة 9 تولّده — هنا مقبض اختبار).</summary>
    private static void MarkSold(FinanceTestServices fx, long carId)
    {
        var sale = new FinancialDocuments
        {
            TenantId = 1,
            DocType = (int)DocType.Sale,
            DocNumber = "SL-TEST-" + carId,
            DocDate = DateTime.UtcNow,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = "LYD",
            OriginalAmount = 100000m,
            RecognitionRate = 1m,
            FunctionalAmount = 100000m,
            CreatedByUserId = 1,
            PostedAt = DateTime.UtcNow,
            PostedByUserId = 1,
        };
        fx.Db.Add(sale);
        fx.Db.SaveChanges();
        fx.Db.Add(new SaleDetails
        {
            SaleDocumentId = sale.Id,
            TenantId = 1,
            CarId = carId,
            CogsSnapshot = 80000m,
            GrossProfitSnapshot = 20000m,
        });
        fx.Db.SaveChanges();
    }

    [Fact]
    public async Task Sc19_CapitalizedMaintenance_CreatesCostComponent_AndObligation()
    {
        var fx = new FinanceTestServices();
        var (centers, orders, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var centerId = await NewCenterAsync(centers);

        var draft = await orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "engine overhaul", 1, "LYD", 500m, null, null, null, null));
        Assert.Equal(500m, draft.FunctionalAmount);
        Assert.Equal("unpaid", draft.PaymentState);

        var posted = await orders.PostAsync(draft.DocumentId);
        Assert.Equal((int)DocumentStatus.Posted, posted.Status);

        // SC-19: مكوّن CapitalizedMaintenance + Dr مخزون / Cr مركز
        var component = fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == draft.DocumentId);
        Assert.Equal(2, component.ComponentClass);
        Assert.Equal(carA, component.CarId);
        Assert.Equal(500m, component.FunctionalAmount);
        Assert.False(component.IsReversed);

        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(500m, lines.Single(l => l.AccountId == fx.AccountId("1200")).Debit);
        var credit = lines.Single(l => l.AccountId == fx.AccountId("2000"));
        Assert.Equal(500m, credit.Credit);
    }

    [Fact]
    public async Task PaymentCreatesNoDoubleCost_LaMukkminMinaAdafa()
    {
        var fx = new FinanceTestServices();
        var (centers, orders, payments) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var centerId = await NewCenterAsync(centers);
        var lyd = await fx.CreateCashboxAsync("Main Safe", "LYD");
        await fx.Cashboxes.CreateEntryAsync(lyd.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 1000m, 1m, fx.AccountId("3000"), null, null));

        var draft = await orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "gearbox repair", 1, "LYD", 500m, null, null, null, null));
        await orders.PostAsync(draft.DocumentId);
        var center = await centers.GetAsync(centerId);
        var componentsBefore = fx.Db.Set<VehicleCostComponents>().Count(c => c.CarId == carA);

        // الدفعة الأولى (جزئي): لا مكوّن من الدفعة إطلاقاً (07 §7 — SC-19)
        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            center.SupplierId,
            lyd.Id,
            200m,
            new[] { new PaymentApplicationSpec(draft.DocumentId, null, 200m, 200m, null) },
            null,
            "first installment"));
        Assert.Equal(componentsBefore, fx.Db.Set<VehicleCostComponents>().Count(c => c.CarId == carA));
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == payment.DocumentId).ToList());

        var afterFirst = await orders.GetAsync(draft.DocumentId);
        Assert.Equal("partial", afterFirst.PaymentState);
        Assert.Equal(300m, afterFirst.OutstandingFunctional);

        // الدفعة الثانية (إكمال)
        await payments.CreateAsync(new CreatePaymentRequest(
            center.SupplierId,
            lyd.Id,
            300m,
            new[] { new PaymentApplicationSpec(draft.DocumentId, null, 300m, 300m, null) },
            null,
            "final installment"));

        var afterSecond = await orders.GetAsync(draft.DocumentId);
        Assert.Equal("paid", afterSecond.PaymentState);
        Assert.Equal(0m, afterSecond.OutstandingFunctional);

        // لا تكلفة مزدوجة: المكوّنات كما كانت
        Assert.Equal(componentsBefore, fx.Db.Set<VehicleCostComponents>().Count(c => c.CarId == carA));
    }

    [Fact]
    public async Task Sc20_ExpenseMaintenance_NoComponent()
    {
        var fx = new FinanceTestServices();
        var (centers, orders, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var centerId = await NewCenterAsync(centers);

        var draft = await orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "oil change", 0, "LYD", 150m, null, null, null, null));
        var posted = await orders.PostAsync(draft.DocumentId);

        // SC-20: لا مكوّن تكلفة + Dr مصروف صيانة / Cr مركز
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList());
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(150m, lines.Single(l => l.AccountId == fx.AccountId("6000")).Debit);
        Assert.Equal(150m, lines.Single(l => l.AccountId == fx.AccountId("2000")).Credit);
        Assert.Equal("unpaid", posted.PaymentState);
    }

    [Fact]
    public async Task CapitalizingAfterSale_Forbidden_ExpenseAllowed()
    {
        var fx = new FinanceTestServices();
        var (centers, orders, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var centerId = await NewCenterAsync(centers);
        MarkSold(fx, carA);

        // بعد البيع: رسملة مرفوضة (07 §7 — 400)
        await Assert.ThrowsAsync<AppValidationException>(() => orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "post-sale repair", 1, "LYD", 300m, null, null, null, null)));

        // بعد البيع: Expense إلزامي ومتاح
        var draft = await orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "post-sale repair", 0, "LYD", 300m, null, null, null, null));
        var posted = await orders.PostAsync(draft.DocumentId);
        Assert.Empty(fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList());
        Assert.Equal("unpaid", posted.PaymentState);
    }

    [Fact]
    public async Task Reverse_ReversesComponent_PaidOrderBlocked()
    {
        var fx = new FinanceTestServices();
        var (centers, orders, payments) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var centerId = await NewCenterAsync(centers);
        var lyd = await fx.CreateCashboxAsync("Main Safe", "LYD");
        await fx.Cashboxes.CreateEntryAsync(lyd.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 1000m, 1m, fx.AccountId("3000"), null, null));

        // عكس أمر مُرأَّس: المكوّن يُعكس معه (SC-19)
        var draft = await orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "body work", 1, "LYD", 400m, null, null, null, null));
        await orders.PostAsync(draft.DocumentId);
        await orders.ReverseAsync(draft.DocumentId, "wrong treatment");
        var component = fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == draft.DocumentId);
        Assert.True(component.IsReversed);
        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == draft.DocumentId).Status);

        // أمر مدفوع: العكس مرفوض حتى تُعكس دفعاته
        var second = await orders.CreateAsync(new CreateMaintenanceOrderRequest(
            carA, centerId, "suspension", 1, "LYD", 250m, null, null, null, null));
        await orders.PostAsync(second.DocumentId);
        var center = await centers.GetAsync(centerId);
        await payments.CreateAsync(new CreatePaymentRequest(
            center.SupplierId,
            lyd.Id,
            250m,
            new[] { new PaymentApplicationSpec(second.DocumentId, null, 250m, 250m, null) },
            null,
            "full payment"));
        var conflict = await Assert.ThrowsAsync<AppException>(() => orders.ReverseAsync(second.DocumentId, "try"));
        Assert.Equal(Motorix.BuildingBlocks.Api.HttpStatus.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task Centers_CrudWithPhonesAndAutoSupplier()
    {
        var fx = new FinanceTestServices();
        var (centers, _, _) = CreateServices(fx);

        var created = await centers.CreateAsync(new CreateMaintenanceCenterRequest(
            "Tripoli Motor Works",
            "main workshop",
            null,
            new[] { new MaintenanceCenterPhoneSpec("office", "091-000-0000") }));

        Assert.True(created.SupplierId > 0);
        Assert.Single(created.Phones);
        var supplier = fx.Db.Set<Suppliers>().Single(s => s.Id == created.SupplierId);
        Assert.Equal("Tripoli Motor Works", supplier.Name);
        Assert.True(supplier.IsActive);

        var fetched = await centers.GetAsync(created.Id);
        Assert.Equal("main workshop", fetched.Notes);
        Assert.Equal("091-000-0000", fetched.Phones.Single().PhoneNumber);
    }
}
