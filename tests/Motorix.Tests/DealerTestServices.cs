using Motorix.Infrastructure.Persistence;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Dealer.Cars;
using Motorix.Modules.Dealer.Customers;
using Motorix.Modules.Dealer.Entities;

namespace Motorix.Tests;

/// <summary>تركيب خدمات المعرض على InMemory لاختبارات المرحلة 3.</summary>
public sealed class DealerTestServices
{
    public DealerTestServices(long tenantId = 1)
    {
        Tenant = new FakeTenantContext(tenantId);
        Db = TestDb.Create(Tenant);
        Db.Add(new CarStatuses { Id = 1, Name = "new" });
        Db.Add(new CarStatuses { Id = 2, Name = "used" });
        Db.Add(new CarStatuses { Id = 3, Name = "damaged" });
        Db.Add(new CarStatuses { Id = 4, Name = "parts" });
        Db.SaveChanges();

        var clock = new SystemClock();
        Cars = new CarService(Db, clock, Tenant, new FakeCurrencyValidator(), new Motorix.BuildingBlocks.Subscriptions.AllowAllSubscriptionGuard());
        Customers = new CustomerService(Db, clock, Tenant);
    }

    public MotorixDbContext Db { get; }

    public FakeTenantContext Tenant { get; }

    public ICarService Cars { get; }

    public ICustomerService Customers { get; }
}
