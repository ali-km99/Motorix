using Motorix.BuildingBlocks.Abstractions;
using Motorix.Infrastructure.Numbering;
using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Tests;

/// <summary>
/// تركيب خدمات المالية على InMemory لاختبارات المرحلة 2 —
/// كل الخدمات الحقيقية (محرك/قيود/فترات/ترقيم) بلا وحدات وهمية.
/// </summary>
public sealed class FinanceTestServices
{
    public FinanceTestServices(long tenantId = 1, long userId = 12345, string functionalCurrency = "LYD", string? sharedStoreName = null)
    {
        Tenant = new FakeTenantContext(tenantId);
        CurrentUser = new FakeCurrentUser(userId);
        var clock = new SystemClock();
        Db = sharedStoreName is null ? TestDb.Create(Tenant) : TestDb.CreateShared(sharedStoreName, Tenant);

        // دليل حسابات مختصر للاختبار (النظام الفعلي يُزرع في Provision)
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "1000", Name = "Cash", AccountType = 0, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "3000", Name = "Equity", AccountType = 3, NormalSide = 1, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "6000", Name = "Expenses", AccountType = 4, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "1200", Name = "VehicleInventory", AccountType = 0, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "2000", Name = "Suppliers", AccountType = 2, NormalSide = 1, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "6100", Name = "ExchangeCommissions", AccountType = 4, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "6200", Name = "FxRealized", AccountType = 4, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "1300", Name = "Customers", AccountType = 1, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "4000", Name = "SalesRevenue", AccountType = 4, NormalSide = 1, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "5000", Name = "Cogs", AccountType = 4, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.Add(new ChartOfAccounts { TenantId = tenantId, Code = "6300", Name = "FxUnrealized", AccountType = 4, NormalSide = 0, IsSystem = true, IsActive = true });
        Db.SaveChanges();

        var numbering = new DocumentNumberingService(Db);
        Periods = new PeriodService(Db, clock, Tenant, CurrentUser);
        var journals = new JournalBuilder(Db, clock, numbering);
        Documents = new DocumentEngine(Db, clock, Tenant, CurrentUser, Periods, journals, numbering);
        Idempotency = new IdempotencyService(Db, clock, Tenant);
        Cashboxes = new CashboxService(
            Db, clock, Tenant, CurrentUser, new FakeCurrencyValidator(), new FakeTenantProfile(functionalCurrency), Periods, journals, numbering);
    }

    public MotorixDbContext Db { get; }

    public FakeTenantContext Tenant { get; }

    public FakeCurrentUser CurrentUser { get; }

    public ICashboxService Cashboxes { get; }

    public IDocumentEngine Documents { get; }

    public IPeriodService Periods { get; }

    public IIdempotencyService Idempotency { get; }

    public long AccountId(string code) => Db.Set<ChartOfAccounts>().First(a => a.Code == code).Id;

    public async Task<Cashboxes> CreateCashboxAsync(string name, string currency)
    {
        var dto = await Cashboxes.CreateAsync(new Motorix.Modules.Finance.Dtos.CreateCashboxRequest(name, currency, 0));
        return Db.Set<Cashboxes>().First(c => c.Id == dto.Id);
    }
}
