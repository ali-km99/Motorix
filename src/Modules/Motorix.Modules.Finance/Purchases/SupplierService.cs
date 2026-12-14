using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Purchases;

/// <summary>
/// موردون (07 §4): CRUD + رصيد مشتق فقط (الالتزامات − الإسندات) — لا يُخزن رصيد أبداً.
/// </summary>
public sealed class SupplierService : ISupplierService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrencyValidator _currencies;

    public SupplierService(IAppDbContext db, IClock clock, ITenantContext tenantContext, ICurrencyValidator currencies)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currencies = currencies;
    }

    public async Task<SupplierDto> CreateAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        Validate(request.Name, request.DefaultCurrencyCode);
        var now = _clock.UtcNow;
        var supplier = new Suppliers
        {
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Country = request.Country,
            DefaultCurrencyCode = request.DefaultCurrencyCode,
            ContactPerson = request.ContactPerson,
            Phone = request.Phone,
            Email = request.Email,
            Notes = request.Notes,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Add(supplier);
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(supplier);
    }

    public async Task<SupplierDto> UpdateAsync(long supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        var supplier = Require(supplierId);
        Validate(request.Name, request.DefaultCurrencyCode);
        supplier.Name = request.Name.Trim();
        supplier.Country = request.Country;
        supplier.DefaultCurrencyCode = request.DefaultCurrencyCode;
        supplier.ContactPerson = request.ContactPerson;
        supplier.Phone = request.Phone;
        supplier.Email = request.Email;
        supplier.Notes = request.Notes;
        supplier.IsActive = request.IsActive;
        supplier.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(supplier);
    }

    public async Task<IReadOnlyList<SupplierDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return _db.Set<Suppliers>()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .ToList()
            .Select(ToDto)
            .ToList();
    }

    public async Task<SupplierDto> GetAsync(long supplierId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return ToDto(Require(supplierId));
    }

    public Task<SupplierBalanceDto> GetBalanceAsync(long supplierId, CancellationToken cancellationToken = default)
    {
        var supplier = Require(supplierId);
        var obligations = PurchasesLedger.ObligationsFunctional(_db, supplierId, null);
        var paid = PurchasesLedger.PaidFunctional(_db, supplierId, null);
        return Task.FromResult(new SupplierBalanceDto(supplierId, supplier.Name, obligations, paid, FinancialPrecision.RoundAmount(obligations - paid)));
    }

    public Task<CustomerBalanceDto> GetCustomerBalanceAsync(long customerId, CancellationToken cancellationToken = default)
    {
        var obligations = PurchasesLedger.ObligationsFunctional(_db, null, customerId);
        var received = PurchasesLedger.PaidFunctional(_db, null, customerId);
        return Task.FromResult(new CustomerBalanceDto(customerId, obligations, received, FinancialPrecision.RoundAmount(obligations - received)));
    }

    private void Validate(string name, string? currencyCode)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new AppValidationException("supplier name is required");
        }

        if (currencyCode is not null && !_currencies.IsSupported(currencyCode))
        {
            throw new AppValidationException("unsupported default currency");
        }
    }

    private Suppliers Require(long supplierId) =>
        _db.Set<Suppliers>().FirstOrDefault(s => s.Id == supplierId && s.TenantId == _tenantContext.RequireTenant())
            ?? throw new NotFoundException("supplier not found");

    private static SupplierDto ToDto(Suppliers s) =>
        new(s.Id, s.Name, s.Country, s.DefaultCurrencyCode, s.ContactPerson, s.Phone, s.Email, s.Notes, s.IsActive);
}
