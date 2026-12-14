using Motorix.BuildingBlocks.Api;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Modules.Dealer.Customers;

/// <summary>عملاء المعرض (المرحلة 3 — B6 هاتف ليبي، B13 ترقيم).</summary>
public interface ICustomerService
{
    Task<CustomerDto> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default);

    Task<CustomerDto> UpdateAsync(long customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default);

    Task<CustomerDto> GetAsync(long customerId, CancellationToken cancellationToken = default);

    Task<PagedResult<CustomerDto>> ListAsync(int page, int pageSize, string? search, CancellationToken cancellationToken = default);

    Task DeleteAsync(long customerId, CancellationToken cancellationToken = default);
}
