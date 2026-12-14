using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Tests;

/// <summary>B6 (هاتف ليبي موحد) + B13 (ترقيم 1–50) على العملاء.</summary>
public class CustomerValidationTests
{
    [Fact]
    public async Task B6_Phone_MustMatchLibyanPattern()
    {
        var fx = new DealerTestServices();
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Customers.CreateAsync(new CreateCustomerRequest("Ali", "12345", null)));
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Customers.CreateAsync(new CreateCustomerRequest("Ali", "0951234567", null)));

        var ok = await fx.Customers.CreateAsync(new CreateCustomerRequest("Ali", "0911234567", null));
        Assert.Equal("0911234567", ok.Phone);

        await Assert.ThrowsAnyAsync<AppException>(() =>
            fx.Customers.UpdateAsync(ok.Id, new UpdateCustomerRequest(null, "0999999999", null)));
    }

    [Fact]
    public async Task B13_Paging_Bounded()
    {
        var fx = new DealerTestServices();
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Customers.ListAsync(0, 20, null));
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Customers.ListAsync(1, 0, null));
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Customers.ListAsync(1, 51, null));

        await fx.Customers.CreateAsync(new CreateCustomerRequest("Ali", "0911234567", null));
        await fx.Customers.CreateAsync(new CreateCustomerRequest("Salem", "0927654321", null));
        var page = await fx.Customers.ListAsync(1, 1, null);

        Assert.Equal(1, page.Items.Count);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task Crud_RoundTrip()
    {
        var fx = new DealerTestServices();
        var created = await fx.Customers.CreateAsync(new CreateCustomerRequest("Ali", "0911234567", "vip"));
        var updated = await fx.Customers.UpdateAsync(created.Id, new UpdateCustomerRequest("Ali Ahmed", null, null));

        Assert.Equal("Ali Ahmed", updated.Name);
        Assert.Equal("0911234567", updated.Phone);

        await fx.Customers.DeleteAsync(created.Id);
        await Assert.ThrowsAnyAsync<AppException>(() => fx.Customers.GetAsync(created.Id));
    }
}
