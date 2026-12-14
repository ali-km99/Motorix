using System.Text.RegularExpressions;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Dealer.Dtos;
using Motorix.Modules.Dealer.Entities;

namespace Motorix.Modules.Dealer.Customers;

/// <summary>
/// عملاء المعرض: الهاتف بنمط ليبي موحد (B6 — 091/092/093/094 + 7 أرقام) والقوائم مُرقَّمة (B13).
/// </summary>
public sealed class CustomerService : ICustomerService
{
    private static readonly Regex LibyanPhone = new(@"^(091|092|093|094)\d{7}$", RegexOptions.Compiled);

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;

    public CustomerService(IAppDbContext db, IClock clock, ITenantContext tenantContext)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
    }

    public async Task<CustomerDto> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        ValidateNameAndPhone(request.Name, request.Phone);

        var customer = new Entities.Customers
        {
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Notes = request.Notes,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow,
        };
        _db.Add(customer);
        await _db.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }

    public async Task<CustomerDto> UpdateAsync(long customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        var customer = RequireCustomer(customerId);
        ValidateNameAndPhone(request.Name ?? customer.Name, request.Phone ?? customer.Phone);

        if (request.Name is not null)
        {
            customer.Name = request.Name.Trim();
        }

        if (request.Phone is not null)
        {
            customer.Phone = request.Phone.Trim();
        }

        if (request.Notes is not null)
        {
            customer.Notes = request.Notes;
        }

        customer.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }

    public async Task<CustomerDto> GetAsync(long customerId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return CustomerDto.From(RequireCustomer(customerId));
    }

    public async Task<PagedResult<CustomerDto>> ListAsync(int page, int pageSize, string? search, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        if (page < 1)
        {
            throw new AppValidationException("page must be >= 1");
        }

        if (pageSize < 1 || pageSize > 50)
        {
            throw new AppValidationException("pageSize must be between 1 and 50 (B13)");
        }

        var query = _db.Set<Entities.Customers>().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Name.Contains(term) || c.Phone.Contains(term));
        }

        var total = query.Count();
        var items = query
            .OrderByDescending(c => c.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList()
            .Select(CustomerDto.From)
            .ToList();
        return new PagedResult<CustomerDto>(items, page, pageSize, total);
    }

    public async Task DeleteAsync(long customerId, CancellationToken cancellationToken = default)
    {
        var customer = RequireCustomer(customerId);
        _db.Remove(customer);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static void ValidateNameAndPhone(string name, string phone)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new AppValidationException("customer name is required");
        }

        // B6: النمط الليبي الموحد (091|092|093|094) + 7 أرقام
        if (!LibyanPhone.IsMatch(phone.Trim()))
        {
            throw new AppValidationException("phone must match Libyan pattern (091|092|093|094) + 7 digits (B6)");
        }
    }

    private Entities.Customers RequireCustomer(long customerId) =>
        _db.Set<Entities.Customers>().FirstOrDefault(c => c.Id == customerId)
            ?? throw new NotFoundException("customer not found");
}
