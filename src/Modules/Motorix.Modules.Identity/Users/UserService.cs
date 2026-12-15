using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Dtos;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Modules.Identity.Management;

/// <summary>
/// إدارة مستخدمي المستأجر الحالي — العزل صارم: كل الاستعلامات مقيّدة بـ TenantId من JWT.
/// الحذف ناعم (IsActive=false). مصفوفة الصلاحيات لكل مستخدم من الكتالوج المعتمد.
/// </summary>
public sealed class UserService : IUserService
{
    private const int MinPasswordLength = 8;

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly Motorix.BuildingBlocks.Subscriptions.ISubscriptionGuard _subscriptions;

    public UserService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        Motorix.BuildingBlocks.Subscriptions.ISubscriptionGuard subscriptions)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _subscriptions = subscriptions;
    }

    public Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var users = _db.Set<Users>()
            .Where(u => u.TenantId == tenantId)
            .OrderBy(u => u.Id)
            .ToList();

        var result = new List<UserDto>(users.Count);
        foreach (var user in users)
        {
            result.Add(ToDto(user));
        }

        return Task.FromResult<IReadOnlyList<UserDto>>(result);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null
            || string.IsNullOrWhiteSpace(request.Username) || request.Username.Length is < 3 or > 50
            || string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@')
            || string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < MinPasswordLength)
        {
            throw new AppValidationException("invalid user payload");
        }

        var tenantId = _tenantContext.RequireTenant();

        // حد الخطة: MaxStaffUsers (docs/01 §3.6 — 403 عند التجاوز)
        _subscriptions.EnsureWithinLimit(
            tenantId,
            "MaxStaffUsers",
            _db.Set<Users>().Count(u => u.TenantId == tenantId));

        var username = request.Username.Trim();
        if (_db.Set<Users>().Any(u => u.TenantId == tenantId && u.Username == username))
        {
            throw new ConflictException("username already exists");
        }

        var permissionIds = ResolvePermissionIds(request.Permissions);
        var now = _clock.UtcNow;
        var user = new Users
        {
            TenantId = tenantId,
            Username = username,
            Email = request.Email.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = "Staff",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        foreach (var permissionId in permissionIds)
        {
            _db.Add(new UserPermissions { UserId = user.Id, PermissionId = permissionId });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(user);
    }

    public async Task<UserDto> UpdateAsync(long userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var user = FindInTenant(userId, tenantId);

        if (request.Email is not null)
        {
            if (!request.Email.Contains('@'))
            {
                throw new AppValidationException("invalid email");
            }

            user.Email = request.Email.Trim();
        }

        if (request.Permissions is not null)
        {
            var existing = _db.Set<UserPermissions>().Where(up => up.UserId == user.Id).ToList();
            foreach (var row in existing)
            {
                _db.Remove(row);
            }

            foreach (var permissionId in ResolvePermissionIds(request.Permissions))
            {
                _db.Add(new UserPermissions { UserId = user.Id, PermissionId = permissionId });
            }
        }

        if (request.IsActive.HasValue)
        {
            if (user.Role == "Owner" && !request.IsActive.Value)
            {
                throw new AppValidationException("cannot deactivate owner");
            }

            user.IsActive = request.IsActive.Value;
        }

        user.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(user);
    }

    public async Task DeactivateAsync(long userId, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var user = FindInTenant(userId, tenantId);
        if (user.Role == "Owner")
        {
            throw new AppValidationException("cannot deactivate owner");
        }

        if (user.Id == _currentUser.UserId)
        {
            throw new AppValidationException("cannot deactivate yourself");
        }

        user.IsActive = false;
        user.RefreshToken = null;
        user.RefreshTokenExpiry = null;
        user.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private Users FindInTenant(long userId, long tenantId) =>
        _db.Set<Users>().FirstOrDefault(u => u.Id == userId && u.TenantId == tenantId)
            ?? throw new NotFoundException("user not found");

    private IReadOnlyList<long> ResolvePermissionIds(IReadOnlyList<string>? codes)
    {
        if (codes is null || codes.Count == 0)
        {
            return Array.Empty<long>();
        }

        var known = _db.Set<Permissions>().Select(p => new { p.Id, p.Code }).ToList();
        var byCode = known.ToDictionary(p => p.Code, p => p.Id);
        var ids = new List<long>(codes.Count);
        foreach (var code in codes.Distinct())
        {
            if (!byCode.TryGetValue(code, out var id))
            {
                throw new AppValidationException($"unknown permission: {code}");
            }

            ids.Add(id);
        }

        return ids;
    }

    private UserDto ToDto(Users user)
    {
        var permissionIds = _db.Set<UserPermissions>()
            .Where(up => up.UserId == user.Id)
            .Select(up => up.PermissionId);
        var codes = _db.Set<Permissions>()
            .Where(p => permissionIds.Contains(p.Id))
            .Select(p => p.Code)
            .ToList();
        return new UserDto(user.Id, user.Username, user.Email, user.Role, user.IsActive, codes, user.CreatedAt);
    }
}
