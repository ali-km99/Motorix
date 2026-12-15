using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Costs;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Payments;
using Motorix.Modules.Finance.Purchases;
using Motorix.Modules.Finance.Reports;
using Motorix.Modules.Finance.Sales;

namespace Motorix.Tests;

/// <summary>
/// المبيعات وCOGS ⭐ (docs/08 §1/§4 — SC-21/45/46/47): snapshot تاريخي لا يتحرك،
/// تعديلات ما بعد البيع بشروط OD-3 الستة، أقساط وتحصيل (OD-5)، والتقرير المزدوج بلا تضارب.
/// </summary>
public class SalesTests
{
    private static (ISaleService Sales, ICustomerPaymentService Collections, ICogsAdjustmentService Cogs, ICarCostService CarCosts, IFinanceReportsService Reports) CreateServices(FinanceTestServices fx, ICurrentUser? currentUser = null)
    {
        var clock = new SystemClock();
        var numbering = new DocumentNumberingService(fx.Db);
        var journals = new JournalBuilder(fx.Db, clock, numbering);
        var user = currentUser ?? fx.CurrentUser;
        ISaleService sales = new SaleService(
            fx.Db, clock, fx.Tenant, user, new FakeCurrencyValidator(), new FakeTenantProfile("LYD"), fx.Periods, journals, numbering, fx.Documents);
        ICustomerPaymentService collections = new CustomerPaymentService(
            fx.Db, clock, fx.Tenant, user, new FakeTenantProfile("LYD"), journals, numbering, fx.Documents);
        ICogsAdjustmentService cogs = new CogsAdjustmentService(
            fx.Db, clock, fx.Tenant, user, new FakeTenantProfile("LYD"), fx.Periods, journals, numbering);
        ICarCostService carCosts = new CarCostService(fx.Db);
        IFinanceReportsService reports = new FinanceReportsService(fx.Db);
        return (sales, collections, cogs, carCosts, reports);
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

    private static async Task<long> NewSupplierAsync(FinanceTestServices fx) =>
        (await new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator())
            .CreateAsync(new CreateSupplierRequest("Late Costs Co", "LY", "LYD", null, null, null, null))).Id;

    private static void AddPurchaseBase(FinanceTestServices fx, long carId, decimal functional)
    {
        var document = new FinancialDocuments
        {
            TenantId = 1,
            DocType = (int)DocType.PurchaseInvoice,
            DocNumber = "PI-TEST-" + carId + "-" + Guid.NewGuid().ToString("N")[..6],
            DocDate = DateTime.UtcNow,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = "LYD",
            OriginalAmount = functional,
            RecognitionRate = 1m,
            FunctionalAmount = functional,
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
    }

    [Fact]
    public async Task Sale_PostsSnapshotCogsAndGross_Historical()
    {
        var fx = new FinanceTestServices();
        var (sales, _, _, _, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        AddPurchaseBase(fx, carA, 6000m);

        var draft = await sales.CreateAsync(new CreateSaleRequest(
            carA, 77, null, "LYD", 9500m, null, null, null, null, "showroom sale"));
        var posted = await sales.PostAsync(draft.DocumentId);

        // snapshot عند الترحيل: COGS = LandedCost؛ Gross = الإيراد − COGS (07 §8.2)
        Assert.Equal(6000m, posted.CogsSnapshot);
        Assert.Equal(3500m, posted.GrossProfitSnapshot);
        Assert.Equal("unpaid", posted.PaymentState);
        Assert.Equal(9500m, posted.OutstandingFunctional);

        // القيد: Dr عملاء + Cr إيراد + Dr COGS / Cr مخزون
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(9500m, lines.Single(l => l.AccountId == fx.AccountId("1300")).Debit);
        Assert.Equal(9500m, lines.Single(l => l.AccountId == fx.AccountId("4000")).Credit);
        Assert.Equal(6000m, lines.Single(l => l.AccountId == fx.AccountId("5000")).Debit);
        Assert.Equal(6000m, lines.Single(l => l.AccountId == fx.AccountId("1200")).Credit);
    }

    [Fact]
    public async Task Sc21_CogsAdjustment_PostSaleCost_SnapshotNeverMoves()
    {
        var fx = new FinanceTestServices();
        var user = new FakeCurrentUser(12345, permissions: new HashSet<string> { "CogsAdjust" });
        var (sales, _, cogs, carCosts, _) = CreateServices(fx, user);
        var carA = NewCar(fx, "kia-a");
        AddPurchaseBase(fx, carA, 6000m);

        var sale = await sales.CreateAsync(new CreateSaleRequest(carA, 77, null, "LYD", 9500m, null, null, null, null, null));
        var postedSale = await sales.PostAsync(sale.DocumentId);
        var cogsBefore = postedSale.CogsSnapshot;
        var grossBefore = postedSale.GrossProfitSnapshot;

        // تكلفة تصل بعد البيع: تعديل COGS + مكوّن PostSale خارج LandedCost (SC-21)
        var supplierId = await NewSupplierAsync(fx);
        var adjustment = await cogs.CreateAsync(new CreateCogsAdjustmentRequest(
            sale.DocumentId,
            "late shipping invoice",
            "https://files/invoice-77.pdf",
            "shipping invoice",
            supplierId,
            null,
            "LYD",
            800m,
            null,
            null,
            null));
        Assert.Equal((int)DocumentStatus.Posted, adjustment.Status);
        Assert.Equal(800m, adjustment.FunctionalAmount);

        // قيد: Dr COGS / Cr موردون (آجل)
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == adjustment.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(800m, lines.Single(l => l.AccountId == fx.AccountId("5000")).Debit);
        Assert.Equal(800m, lines.Single(l => l.AccountId == fx.AccountId("2000")).Credit);

        // مكوّن PostSale خارج LandedCost
        var component = fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == adjustment.DocumentId);
        Assert.Equal(5, component.ComponentClass);
        var report = await carCosts.GetCostAsync(carA);
        Assert.Equal(6000m, report.LandedCost);

        // الشرط 4: snapshot لا يتحرك أبداً
        var afterSale = await sales.GetAsync(sale.DocumentId);
        Assert.Equal(cogsBefore, afterSale.CogsSnapshot);
        Assert.Equal(grossBefore, afterSale.GrossProfitSnapshot);
    }

    [Fact]
    public async Task Sc45_Od3Gates_RejectWithoutReasonAttachmentOrPermission()
    {
        var fx = new FinanceTestServices();
        var user = new FakeCurrentUser(12345, permissions: new HashSet<string> { "CogsAdjust" });
        var (sales, _, cogs, _, _) = CreateServices(fx, user);
        var carA = NewCar(fx, "kia-a");
        AddPurchaseBase(fx, carA, 6000m);
        var sale = await sales.CreateAsync(new CreateSaleRequest(carA, 77, null, "LYD", 9500m, null, null, null, null, null));
        await sales.PostAsync(sale.DocumentId);

        // بدون سبب: مرفوض (OD-3-1)
        await Assert.ThrowsAsync<AppValidationException>(() => cogs.CreateAsync(new CreateCogsAdjustmentRequest(
            sale.DocumentId, string.Empty, "https://files/x.pdf", null, null, null, "LYD", 100m, null, null, null)));

        // بدون مرفق: مرفوض (OD-3-2)
        await Assert.ThrowsAsync<AppValidationException>(() => cogs.CreateAsync(new CreateCogsAdjustmentRequest(
            sale.DocumentId, "reason", string.Empty, null, null, null, "LYD", 100m, null, null, null)));

        // بدون صلاحية CogsAdjust: مرفوض 403 (OD-3-3)
        var (_, _, unprivilegedCogs, _, _) = CreateServices(fx, new FakeCurrentUser(12345, permissions: new HashSet<string>()));
        var forbidden = await Assert.ThrowsAsync<ForbiddenException>(() => unprivilegedCogs.CreateAsync(new CreateCogsAdjustmentRequest(
            sale.DocumentId, "reason", "https://files/x.pdf", null, null, null, "LYD", 100m, null, null, null)));
        Assert.Equal(HttpStatus.Forbidden, forbidden.StatusCode);

        // بالشروط الستة: مقبول
        var ok = await cogs.CreateAsync(new CreateCogsAdjustmentRequest(
            sale.DocumentId, "reason", "https://files/x.pdf", null, await NewSupplierAsync(fx), null, "LYD", 100m, null, null, null));
        Assert.Equal((int)DocumentStatus.Posted, ok.Status);
    }

    [Fact]
    public async Task Sc46_SaleWithTwoInstallments_PayFirst_RemainingWithDueDate()
    {
        var fx = new FinanceTestServices();
        var (sales, collections, _, _, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        AddPurchaseBase(fx, carA, 6000m);

        var draft = await sales.CreateAsync(new CreateSaleRequest(
            carA,
            77,
            null,
            "LYD",
            9500m,
            null,
            null,
            null,
            new[]
            {
                new SaleInstallmentSpec(DateTime.UtcNow.AddDays(30), 5000m, "first"),
                new SaleInstallmentSpec(DateTime.UtcNow.AddDays(60), 4500m, "second"),
            },
            null));
        var posted = await sales.PostAsync(draft.DocumentId);
        Assert.Equal(2, posted.Installments.Count);

        var lyd = await fx.CreateCashboxAsync("Main Safe", "LYD");

        // سداد قسط أول (إسناد لقسط — OD-5)
        await collections.CollectAsync(new CreateCollectionRequest(
            77,
            lyd.Id,
            5000m,
            new[] { new PaymentApplicationSpec(draft.DocumentId, posted.Installments[0].InstallmentId, 5000m, 5000m, null) },
            null,
            "first installment"));

        var after = await sales.GetAsync(draft.DocumentId);
        Assert.Equal(5000m, after.Installments[0].PaidFunctional);
        Assert.Equal(0m, after.Installments[0].OutstandingFunctional);
        Assert.Equal(4500m, after.Installments[1].OutstandingFunctional);
        Assert.Equal("partial", after.PaymentState);
        Assert.Equal(4500m, after.OutstandingFunctional);
    }

    [Fact]
    public async Task Sc47_DualReport_CashVsAccounting_IdentityHolds()
    {
        var fx = new FinanceTestServices();
        var (sales, collections, _, carCosts, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");

        // سلسلة مصغرة: شراء 600 KRW (اعتراف 0.012) + تخصيص بسعر لوت 0.01 + سداد 600 KRW
        var krw = await fx.CreateCashboxAsync("KRW Safe", "KRW");
        await fx.Cashboxes.CreateEntryAsync(krw.Id, new CashEntryRequest((int)CashboxEntryDirection.In, 1000m, 0.01m, fx.AccountId("3000"), null, null));
        var purchase = new FinancialDocuments
        {
            TenantId = 1,
            DocType = (int)DocType.PurchaseInvoice,
            DocNumber = "PI-KRW-1",
            DocDate = DateTime.UtcNow,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = "KRW",
            OriginalAmount = 600m,
            RecognitionRate = 0.012m,
            FunctionalAmount = 7.2m,
            CreatedByUserId = 1,
            PostedAt = DateTime.UtcNow,
            PostedByUserId = 1,
        };
        fx.Db.Add(purchase);
        fx.Db.SaveChanges();
        fx.Db.Add(new VehicleCostComponents
        {
            TenantId = 1,
            CarId = carA,
            ComponentClass = 0,
            SourceDocumentId = purchase.Id,
            CurrencyCode = "KRW",
            OriginalAmount = 600m,
            RecognitionRate = 0.012m,
            FunctionalAmount = 7.2m,
            RecognizedAt = DateTime.UtcNow,
        });

        // تخصيص بسعر العقد الفعلي (0.01) — طبقة اللوتات (07 §8.3)
        var deal = new FinancialDocuments
        {
            TenantId = 1,
            DocType = (int)DocType.ExchangeDeal,
            DocNumber = "XD-TEST-1",
            DocDate = DateTime.UtcNow,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = "LYD",
            OriginalAmount = 10m,
            RecognitionRate = 1m,
            FunctionalAmount = 10m,
            CreatedByUserId = 1,
            PostedAt = DateTime.UtcNow,
            PostedByUserId = 1,
        };
        fx.Db.Add(deal);
        fx.Db.SaveChanges();
        fx.Db.Add(new ExchangeDealAllocations
        {
            TenantId = 1,
            DealDocumentId = deal.Id,
            TargetType = 0,
            TargetCarId = carA,
            AllocatedReceivedUnits = 600m,
        });
        fx.Db.Add(new CurrencyLots
        {
            TenantId = 1,
            CashboxId = krw.Id,
            SourceDocumentId = deal.Id,
            CurrencyCode = "KRW",
            LotDate = DateTime.UtcNow,
            UnitsReceived = 1000m,
            EffectiveRate = 0.01m,
            BookCostFunctional = 10m,
        });
        fx.Db.SaveChanges();

        // سداد 600 KRW من الخزينة (استهلاك مخصص بسعر اللوت)
        var suppliers = new SupplierService(fx.Db, new SystemClock(), fx.Tenant, new FakeCurrencyValidator());
        var supplier = await suppliers.CreateAsync(new CreateSupplierRequest("KRW Supplier", "KR", "KRW", null, null, null, null));
        purchase.SupplierId = supplier.Id;
        fx.Db.SaveChanges();
        var payments = new PaymentService(
            fx.Db, new SystemClock(), fx.Tenant, fx.CurrentUser, new FakeTenantProfile("LYD"), new FakeCurrencyValidator(), new JournalBuilder(fx.Db, new SystemClock(), new DocumentNumberingService(fx.Db)), new DocumentNumberingService(fx.Db), fx.Documents);
        await payments.CreateAsync(new CreatePaymentRequest(
            supplier.Id,
            krw.Id,
            600m,
            new[] { new PaymentApplicationSpec(purchase.Id, null, 600m, 6m, null) },
            null,
            "settle in KRW"));

        var report = await carCosts.GetCostAsync(carA);

        // المحاسبي: 7.2 (بسعر الاعتراف) — النقدي الفعلي: 6 (600 × 0.01 من التخصيص)
        Assert.Equal(7.2m, report.LandedCost);
        Assert.Equal(6m, report.ActualCashCost);
        Assert.Equal(6m, report.AllocatedCashCost);
        Assert.Equal(0m, report.MwaConsumedCost);

        // SC-47: الهوية الحتمية — الجسر = الفرق، ومكوّنا النقدية يجمعان إليه
        Assert.Equal(report.ActualCashCost - report.LandedCost, report.FxBridge);
        Assert.Equal(report.ActualCashCost, report.AllocatedCashCost + report.MwaConsumedCost);
    }

    [Fact]
    public async Task ProfitReport_GrossAdjustedAndSnapshotStable()
    {
        var fx = new FinanceTestServices();
        var user = new FakeCurrentUser(12345, permissions: new HashSet<string> { "CogsAdjust" });
        var (sales, _, cogs, _, reports) = CreateServices(fx, user);
        var carA = NewCar(fx, "kia-a");
        AddPurchaseBase(fx, carA, 6000m);

        var sale = await sales.CreateAsync(new CreateSaleRequest(carA, 77, null, "LYD", 9500m, null, null, null, null, null));
        await sales.PostAsync(sale.DocumentId);
        await cogs.CreateAsync(new CreateCogsAdjustmentRequest(
            sale.DocumentId, "late cost", "https://files/x.pdf", null, await NewSupplierAsync(fx), null, "LYD", 500m, null, null, null));

        var report = await reports.ProfitAsync(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1));
        Assert.Equal(9500m, report.Revenue);
        Assert.Equal(6000m, report.CogsSnapshots);
        Assert.Equal(3500m, report.GrossProfit);
        Assert.Equal(500m, report.PostSaleAdjustments);

        // «الربح المعدَّل» = الخام − ما بعد البيع (سطر منفصل)
        Assert.Equal(3000m, report.AdjustedProfit);
        var line = Assert.Single(report.Sales);
        Assert.Equal(6000m, line.CogsSnapshot);
        Assert.Equal(3500m, line.GrossProfitSnapshot);
        Assert.Equal(3000m, line.AdjustedProfit);
    }
}
