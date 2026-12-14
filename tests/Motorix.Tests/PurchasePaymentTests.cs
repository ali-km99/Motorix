using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Payments;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Tests;

/// <summary>
/// المشتريات والموردون ⭐ (docs/08 §4 — SC-9/11/18/22/30/33/34/43/52 + OD-5):
/// فاتورة بسعر معاملة عند الاعتراف، ترحيل يولّد PurchaseBase والتزام مورد،
/// الدفعة تخفض الالتزام ولا تنشئ تكلفة (اختبار صريح)، فرق عملة محقق مستقل،
/// وإعادة إسند المدفوعات عند التصحيح في نفس المعاملة (BR-R3).
/// </summary>
public class PurchasePaymentTests
{
    private static (ISupplierService Suppliers, IPurchaseInvoiceService Invoices, IPaymentService Payments, IInstallmentService Installments) CreateServices(FinanceTestServices fx)
    {
        var clock = new SystemClock();
        var numbering = new DocumentNumberingService(fx.Db);
        var journals = new JournalBuilder(fx.Db, clock, numbering);
        var documents = fx.Documents;
        ISupplierService suppliers = new SupplierService(fx.Db, clock, fx.Tenant, new FakeCurrencyValidator());
        IPurchaseInvoiceService invoices = new PurchaseInvoiceService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeCurrencyValidator(), new FakeTenantProfile("LYD"), fx.Periods, journals, numbering, documents);
        IPaymentService payments = new PaymentService(
            fx.Db, clock, fx.Tenant, fx.CurrentUser, new FakeTenantProfile("LYD"), new FakeCurrencyValidator(), journals, numbering, documents);
        IInstallmentService installments = new InstallmentService(fx.Db, fx.Tenant);
        return (suppliers, invoices, payments, installments);
    }

    private static async Task FundAsync(FinanceTestServices fx, long cashboxId, decimal amount, decimal rate) =>
        await fx.Cashboxes.CreateEntryAsync(
            cashboxId,
            new CashEntryRequest((int)CashboxEntryDirection.In, amount, rate, fx.AccountId("3000"), null, null));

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

    private static async Task<long> NewSupplierAsync(ISupplierService suppliers, string name = "Seoul Auto") =>
        (await suppliers.CreateAsync(new CreateSupplierRequest(name, "KR", "KRW", null, null, null, null))).Id;

    [Fact]
    public async Task Purchase_Post_CreatesPurchaseBasePerCar_AndSupplierObligation()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, _, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(suppliers);

        var draft = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "KRW",
            null,
            DateTime.UtcNow.AddDays(30),
            0.01m,
            "container 1",
            new[]
            {
                new PurchaseLineSpec(carA, "unit A", 12000000m, null),
                new PurchaseLineSpec(carB, "unit B", 8000000m, null),
            }));
        Assert.Equal((int)DocumentStatus.Draft, draft.Status);
        Assert.Equal(20000000m, draft.OriginalAmount);
        Assert.Equal(200000m, draft.FunctionalAmount);

        var posted = await invoices.PostAsync(draft.DocumentId);
        Assert.Equal((int)DocumentStatus.Posted, posted.Status);

        // مكوّن «شراء أساسي» لكل سيارة — التكلفة تُولد هنا مرة واحدة (07 §4.2)
        var components = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == draft.DocumentId).ToList();
        Assert.Equal(2, components.Count);
        Assert.All(components, c => Assert.Equal(0, c.ComponentClass));
        Assert.Equal(120000m, components.Single(c => c.CarId == carA).FunctionalAmount);
        Assert.Equal(80000m, components.Single(c => c.CarId == carB).FunctionalAmount);

        // القيد: Dr مخزون المركبات / Cr الموردون
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == draft.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(200000m, lines.Single(l => l.AccountId == fx.AccountId("2000")).Credit);
        Assert.Equal(200000m, lines.Where(l => l.AccountId == fx.AccountId("1200")).Sum(l => l.Debit));

        // لا حركة نقدية على الفاتورة
        Assert.Empty(fx.Db.Set<CashboxEntries>().Where(e => e.DocumentId == draft.DocumentId).ToList());
    }

    [Fact]
    public async Task Sc11_ForeignPurchase_PartialPayment_ReducesObligation_CreatesNoCost()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var krw = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, krw.Id, 20000000m, 0.01m);
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "KRW",
            null,
            DateTime.UtcNow.AddDays(30),
            0.01m,
            null,
            new[]
            {
                new PurchaseLineSpec(carA, null, 12000000m, null),
                new PurchaseLineSpec(carB, null, 8000000m, null),
            }));
        await invoices.PostAsync(invoice.DocumentId);
        var componentsBefore = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == invoice.DocumentId).Select(c => c.FunctionalAmount).ToList();

        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            krw.Id,
            5000000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 5000000m, 50000m, null) },
            null,
            "first installment"));

        Assert.Equal(5000000m, payment.Amount);
        Assert.Equal(50000m, payment.AppliedFunctional);
        var view = await invoices.GetAsync(invoice.DocumentId);
        Assert.Equal(150000m, view.OutstandingFunctional); // 200,000 − 50,000

        // الدفعة تخفض الالتزام ولا تنشئ تكلفة — مكوّنات التكلفة قبل/بعد متطابقة (الاختبار الصريح)
        var componentsAfter = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == invoice.DocumentId).Select(c => c.FunctionalAmount).ToList();
        Assert.Equal(componentsBefore, componentsAfter);
        Assert.Equal(2, componentsAfter.Count);

        // حركة الخزينة خروج فقط
        var outflow = fx.Db.Set<CashboxEntries>().Single(e => e.DocumentId == payment.DocumentId);
        Assert.Equal((int)CashboxEntryDirection.Out, outflow.Direction);
        Assert.Equal(5000000m, outflow.Amount);
    }

    [Fact]
    public async Task Sc11_PaymentReversal_RestoresObligation_LeavesInvoiceIntact()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var krw = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, krw.Id, 20000000m, 0.01m);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "KRW",
            null,
            null,
            0.01m,
            null,
            new[] { new PurchaseLineSpec(carA, null, 10000000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);

        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            krw.Id,
            4000000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 4000000m, 40000m, null) },
            null,
            null));
        await payments.ReverseAsync(payment.DocumentId, "wrong amount");

        // العكس مستقل عن الفاتورة (#18): الالتزام يعود كاملاً والفاتورة سليمة
        Assert.Equal((int)DocumentStatus.Reversed, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == payment.DocumentId).Status);
        Assert.Equal((int)DocumentStatus.Posted, fx.Db.Set<FinancialDocuments>().Single(d => d.Id == invoice.DocumentId).Status);
        var view = await invoices.GetAsync(invoice.DocumentId);
        Assert.Equal(0m, view.PaidFunctional);
        Assert.Equal(100000m, view.OutstandingFunctional);
    }

    [Fact]
    public async Task Sc18_InvoicePaidInParts_ApplicationsBounded()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await FundAsync(fx, lyd.Id, 200000m, 1m);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 100000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);

        foreach (var amount in new[] { 30000m, 30000m, 40000m })
        {
            await payments.CreateAsync(new CreatePaymentRequest(
                supplierId,
                lyd.Id,
                amount,
                new[] { new PaymentApplicationSpec(invoice.DocumentId, null, amount, amount, null) },
                null,
                null));
        }

        var view = await invoices.GetAsync(invoice.DocumentId);
        Assert.Equal(100000m, view.PaidFunctional);
        Assert.Equal(0m, view.OutstandingFunctional);

        // إسند يتجاوز المستحق مرفوض (SC-18)
        await Assert.ThrowsAsync<AppValidationException>(() => payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            1000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 1000m, 1000m, null) },
            null,
            null)));
    }

    [Fact]
    public async Task Sc22_DuplicatePayment_SameIdempotencyKey_NoDuplicate()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await FundAsync(fx, lyd.Id, 100000m, 1m);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 50000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);

        var request = new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            50000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 50000m, 50000m, null) },
            null,
            null);
        var first = await fx.Idempotency.ExecuteAsync(
            "pay-1", "POST /api/v1/finance/payments", "hash", token => payments.CreateAsync(request, token), CancellationToken.None);
        var replay = await fx.Idempotency.ExecuteAsync(
            "pay-1", "POST /api/v1/finance/payments", "hash", token => payments.CreateAsync(request, token), CancellationToken.None);

        Assert.Equal(first.DocumentId, replay.DocumentId);
        Assert.Single(fx.Db.Set<FinancialDocuments>().Where(d => d.DocType == (int)DocType.Payment).ToList());
    }

    [Fact]
    public async Task Sc30_ForeignCashboxPayment_MwaBook_LotsIntact_RealizedFxLine()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var usd = await fx.CreateCashboxAsync("USD Safe", "USD");
        await FundAsync(fx, usd.Id, 100m, 4.5m);
        await FundAsync(fx, usd.Id, 50m, 4.6m);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "USD",
            null,
            null,
            4.5m,
            null,
            new[] { new PurchaseLineSpec(carA, null, 150m, null) }));
        await invoices.PostAsync(invoice.DocumentId);

        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            usd.Id,
            150m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 150m, 675m, null) },
            null,
            null));

        // الخصم بالقيمة المحمَّلة والخروج بقيمة MWA (4.53333333) — الفرق فرق محقق في قيد مستقل (OD-4)
        Assert.Equal(680.0000m, payment.FunctionalAmount);
        Assert.Equal(5.0000m, payment.RealizedFx);
        var journal = fx.Db.Set<JournalEntries>().Single(j => j.DocumentId == payment.DocumentId);
        var lines = fx.Db.Set<JournalLines>().Where(l => l.EntryId == journal.Id).ToList();
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        var fxLine = Assert.Single(lines, l => l.AccountId == fx.AccountId("6200"));
        Assert.Equal(5.0000m, fxLine.Debit);
        Assert.Equal(675m, lines.Single(l => l.AccountId == fx.AccountId("2000")).Debit);

        // سجل اللوتات كاملاً (OD-4) — والتكلفة لا تتغير
        var usdLots = fx.Db.Set<CurrencyLots>().Where(l => l.CashboxId == usd.Id).ToList();
        Assert.Equal(2, usdLots.Count);
        Assert.Contains(usdLots, l => l.UnitsReceived == 100m && l.EffectiveRate == 4.5m);
        Assert.Contains(usdLots, l => l.UnitsReceived == 50m && l.EffectiveRate == 4.6m);
        Assert.Equal(675m, fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == invoice.DocumentId).FunctionalAmount);
    }

    [Fact]
    public async Task Sc33_OnePayment_TwoInvoices()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await FundAsync(fx, lyd.Id, 200000m, 1m);
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(suppliers);

        var first = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 100000m, null) }));
        await invoices.PostAsync(first.DocumentId);
        var second = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carB, null, 50000m, null) }));
        await invoices.PostAsync(second.DocumentId);

        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            150000m,
            new[]
            {
                new PaymentApplicationSpec(first.DocumentId, null, 100000m, 100000m, null),
                new PaymentApplicationSpec(second.DocumentId, null, 50000m, 50000m, null),
            },
            null,
            null));

        Assert.Equal(2, payment.Applications.Count);
        Assert.Equal(150000m, payment.Applications.Sum(a => a.AppliedFunctional));
        Assert.Equal(0m, (await invoices.GetAsync(first.DocumentId)).OutstandingFunctional);
        Assert.Equal(0m, (await invoices.GetAsync(second.DocumentId)).OutstandingFunctional);
    }

    [Fact]
    public async Task Sc34_ReplacePaidInvoice_ReappliesApplications_InSameOperation()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await FundAsync(fx, lyd.Id, 150000m, 1m);
        var carA = NewCar(fx, "kia-a");
        var carB = NewCar(fx, "kia-b");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 100000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);
        await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            100000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 100000m, 100000m, null) },
            null,
            null));

        // عكس مفرغ لفاتورة مدفوعة مرفوض — مسار البديل إلزامي (BR-R3)
        await Assert.ThrowsAsync<AppException>(() => invoices.ReverseAsync(invoice.DocumentId, "wrong lines"));

        var replacement = await invoices.ReplaceAsync(invoice.DocumentId, new ReplacePurchaseInvoiceRequest(
            "wrong lines",
            null,
            null,
            null,
            new[]
            {
                new PurchaseLineSpec(carA, null, 60000m, null),
                new PurchaseLineSpec(carB, null, 40000m, null),
            }));

        // الأصل معكوس ويربط بالبديل
        var original = fx.Db.Set<FinancialDocuments>().Single(d => d.Id == invoice.DocumentId);
        Assert.Equal((int)DocumentStatus.Reversed, original.Status);
        Assert.Equal(replacement.DocumentId, original.ReplacedById);

        // إعادة الإسند للبديل في نفس المعاملة (BR-R3 — SC-34)
        var applications = fx.Db.Set<PaymentApplications>().Where(a => a.TargetDocumentId == replacement.DocumentId).ToList();
        Assert.Single(applications);
        Assert.Equal(100000m, applications[0].AppliedFunctional);
        Assert.Empty(fx.Db.Set<PaymentApplications>().Where(a => a.TargetDocumentId == invoice.DocumentId).ToList());

        // التكلفة: القديم معكوس والجديد مولَّد بالسطور المصححة
        Assert.All(fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == invoice.DocumentId).ToList(), c => Assert.True(c.IsReversed));
        var newComponents = fx.Db.Set<VehicleCostComponents>().Where(c => c.SourceDocumentId == replacement.DocumentId).ToList();
        Assert.Equal(2, newComponents.Count);
        Assert.Equal(60000m, newComponents.Single(c => c.CarId == carA).FunctionalAmount);
        Assert.Equal(40000m, newComponents.Single(c => c.CarId == carB).FunctionalAmount);
    }

    [Fact]
    public async Task Sc43_SameCurrency_MwaDiff_RealizedFx_CostUnchanged()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var krw = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, krw.Id, 200000m, 0.012m); // MWA = 0.012 ≠ سعر الاعتراف 0.01
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "KRW",
            null,
            null,
            0.01m,
            null,
            new[] { new PurchaseLineSpec(carA, null, 100000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);

        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            krw.Id,
            100000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 100000m, 1000m, null) },
            null,
            null));

        // فرق العملة المحقق قيد مستقل — التكلفة لا تتغير (OD-4/SC-43)
        Assert.Equal(1200m, payment.FunctionalAmount);
        Assert.Equal(200m, payment.RealizedFx);
        Assert.Equal(1000m, fx.Db.Set<VehicleCostComponents>().Single(c => c.SourceDocumentId == invoice.DocumentId).FunctionalAmount);
    }

    [Fact]
    public async Task Sc52_AdvancePayment_WithoutInvoice_TrackedAsAdvance()
    {
        var fx = new FinanceTestServices();
        var (suppliers, _, payments, _) = CreateServices(fx);
        var krw = await fx.CreateCashboxAsync("Seoul KRW", "KRW");
        await FundAsync(fx, krw.Id, 1000000m, 0.01m);
        var supplierId = await NewSupplierAsync(suppliers);

        var payment = await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            krw.Id,
            500000m,
            null,
            null,
            "advance"));

        Assert.Equal(0m, payment.AppliedFunctional);
        Assert.Equal(5000m, payment.AdvanceFunctional);
        Assert.Equal(0m, payment.RealizedFx);

        // الرصيد المشتق يعكس المقدَّم (سالب = مقدَّم عند المورد)
        var balance = await suppliers.GetBalanceAsync(supplierId);
        Assert.Equal(0m, balance.ObligationsFunctional);
        Assert.Equal(5000m, balance.PaidFunctional);
        Assert.Equal(-5000m, balance.RemainingFunctional);
    }

    [Fact]
    public async Task Od5_Installments_ScheduleAndApply_WithBounds()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, installments) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await FundAsync(fx, lyd.Id, 100000m, 1m);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 100000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);

        var schedule = await installments.CreateAsync(new CreateInstallmentsRequest(
            invoice.DocumentId,
            new[]
            {
                new InstallmentSpec(DateTime.UtcNow.AddDays(10), 50000m, null),
                new InstallmentSpec(DateTime.UtcNow.AddDays(20), 50000m, null),
            }));
        Assert.Equal(2, schedule.Count);
        Assert.Equal(100000m, schedule.Sum(i => i.OriginalAmount));

        // جدول يتجاوز مبلغ المستند مرفوض (OD-5)
        await Assert.ThrowsAsync<AppValidationException>(() => installments.CreateAsync(new CreateInstallmentsRequest(
            invoice.DocumentId,
            new[] { new InstallmentSpec(DateTime.UtcNow.AddDays(30), 1m, null) })));

        // إسناد دفعة للقسط الأول + حدود القسط
        var first = schedule[0];
        await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            30000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, first.Id, 30000m, 30000m, null) },
            null,
            null));
        await Assert.ThrowsAsync<AppValidationException>(() => payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            25000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, first.Id, 25000m, 25000m, null) },
            null,
            null)));

    }

    [Fact]
    public async Task SupplierBalance_Derived_ObligationsMinusPaid()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, payments, _) = CreateServices(fx);
        var lyd = await fx.CreateCashboxAsync("Main LYD", "LYD");
        await FundAsync(fx, lyd.Id, 150000m, 1m);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "LYD",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 100000m, null) }));
        await invoices.PostAsync(invoice.DocumentId);
        await payments.CreateAsync(new CreatePaymentRequest(
            supplierId,
            lyd.Id,
            40000m,
            new[] { new PaymentApplicationSpec(invoice.DocumentId, null, 40000m, 40000m, null) },
            null,
            null));

        var balance = await suppliers.GetBalanceAsync(supplierId);
        Assert.Equal(100000m, balance.ObligationsFunctional);
        Assert.Equal(40000m, balance.PaidFunctional);
        Assert.Equal(60000m, balance.RemainingFunctional);
    }

    [Fact]
    public async Task RecognitionRate_FromFxRates_WhenNotDocumented()
    {
        var fx = new FinanceTestServices();
        var (suppliers, invoices, _, _) = CreateServices(fx);
        var carA = NewCar(fx, "kia-a");
        var supplierId = await NewSupplierAsync(suppliers);
        fx.Db.Add(new FxRates { CurrencyCode = "KRW", RateDate = DateTime.UtcNow.Date, Rate = 0.009m, Source = "Manual" });
        fx.Db.SaveChanges();

        var invoice = await invoices.CreateDraftAsync(new CreatePurchaseInvoiceRequest(
            supplierId,
            "KRW",
            null,
            null,
            null,
            null,
            new[] { new PurchaseLineSpec(carA, null, 1000000m, null) }));

        // سعر المعاملة من FxRates عند عدم توثيقه — لا يُشتق من قيمة اللوت (07 §4.1)
        Assert.Equal(0.009m, invoice.RecognitionRate);
        Assert.Equal(9000m, invoice.FunctionalAmount);
    }
}
