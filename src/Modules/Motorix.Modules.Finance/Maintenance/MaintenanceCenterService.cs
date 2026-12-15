using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Maintenance;

/// <summary>مراكز الصيانة (07 §7): كل مركز له مورد ذو التزام («كل من له التزام» = مورد) —
/// عليه تُسجَّل الالتزامات وتسدَّد الدفعات عبر محرك الدفع الموحّد.</summary>
public sealed class MaintenanceCenterService : IMaintenanceCenterService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;

    public MaintenanceCenterService(IAppDbContext db, IClock clock, ITenantContext tenantContext)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
    }

    public async Task<MaintenanceCenterDto> CreateAsync(CreateMaintenanceCenterRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new AppValidationException("maintenance center name is required");
        }

        if (_db.Set<MaintenanceCenters>().Any(c => c.TenantId == tenantId && c.Name == request.Name))
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "maintenance center name already exists");
        }

        long supplierId;
        if (request.SupplierId.HasValue)
        {
            var supplier = _db.Set<Suppliers>().FirstOrDefault(s => s.Id == request.SupplierId.Value && s.IsActive)
                ?? throw new NotFoundException("supplier not found or inactive");
            supplierId = supplier.Id;
        }
        else
        {
            // وجه مالي تلقائي: مورد باسم المركز (07: كل من له التزام = مورد)
            var supplier = new Suppliers
            {
                TenantId = tenantId,
                Name = request.Name,
                IsActive = true,
                CreatedAt = _clock.UtcNow,
                UpdatedAt = _clock.UtcNow,
            };
            _db.Add(supplier);
            await _db.SaveChangesAsync(cancellationToken);
            supplierId = supplier.Id;
        }

        var center = new MaintenanceCenters
        {
            TenantId = tenantId,
            Name = request.Name,
            Notes = request.Notes,
            SupplierId = supplierId,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow,
        };
        _db.Add(center);
        await _db.SaveChangesAsync(cancellationToken);

        if (request.Phones is not null)
        {
            foreach (var phone in request.Phones)
            {
                if (string.IsNullOrWhiteSpace(phone.PhoneNumber))
                {
                    throw new AppValidationException("phone number is required");
                }

                _db.Add(new MaintenanceCenterPhones
                {
                    CenterId = center.Id,
                    Label = phone.Label,
                    PhoneNumber = phone.PhoneNumber,
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        return await GetAsync(center.Id, cancellationToken);
    }

    public async Task<MaintenanceCenterDto> GetAsync(long centerId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var tenantId = _tenantContext.RequireTenant();
        var center = _db.Set<MaintenanceCenters>().FirstOrDefault(c => c.Id == centerId && c.TenantId == tenantId)
            ?? throw new NotFoundException("maintenance center not found");
        var phones = _db.Set<MaintenanceCenterPhones>()
            .Where(p => p.CenterId == centerId)
            .OrderBy(p => p.Id)
            .ToList()
            .Select(p => new MaintenanceCenterPhoneSpec(p.Label, p.PhoneNumber))
            .ToList();
        return new MaintenanceCenterDto(center.Id, center.Name, center.Notes, center.SupplierId, phones);
    }

    public async Task<IReadOnlyList<MaintenanceCenterDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var tenantId = _tenantContext.RequireTenant();
        var centers = _db.Set<MaintenanceCenters>()
            .Where(c => c.TenantId == tenantId)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .ToList();
        var result = new List<MaintenanceCenterDto>();
        foreach (var id in centers)
        {
            var center = _db.Set<MaintenanceCenters>().First(c => c.Id == id);
            var phones = _db.Set<MaintenanceCenterPhones>()
                .Where(p => p.CenterId == id)
                .OrderBy(p => p.Id)
                .ToList()
                .Select(p => new MaintenanceCenterPhoneSpec(p.Label, p.PhoneNumber))
                .ToList();
            result.Add(new MaintenanceCenterDto(center.Id, center.Name, center.Notes, center.SupplierId, phones));
        }

        return result;
    }
}
