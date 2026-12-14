using System.Text.RegularExpressions;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Identity.Dtos;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Modules.Identity.Auth;

/// <summary>
/// منطق المصادقة الكامل: تسجيل المعرض (Tenant+Owner+توكنات+العملة) + الدخول + التدوير + الخروج.
/// عزل صارم: الـ TenantId يُستخرج من سياق JWT أو من التحقق بالسطر فقط، ولا يُقبل من حمولة العميل أبداً.
/// </summary>
public sealed class AuthService : IAuthService
{
    private const int MinPasswordLength = 8;
    private static readonly Regex SlugPattern = new("^[a-z0-9-]{3,50}$", RegexOptions.Compiled);

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly ITenantProvisioner _tenantProvisioner;
    private readonly ICurrencyValidator _currencyValidator;

    public AuthService(
        IAppDbContext db,
        IClock clock,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        ITenantProvisioner tenantProvisioner,
        ICurrencyValidator currencyValidator)
    {
        _db = db;
        _clock = clock;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _tenantProvisioner = tenantProvisioner;
        _currencyValidator = currencyValidator;
    }

    public async Task<TokenResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null
            || string.IsNullOrWhiteSpace(request.TenantName)
            || string.IsNullOrWhiteSpace(request.TenantSlug) || !SlugPattern.IsMatch(request.TenantSlug)
            || string.IsNullOrWhiteSpace(request.OwnerUsername) || request.OwnerUsername.Length is < 3 or > 50
            || string.IsNullOrWhiteSpace(request.OwnerEmail) || !request.OwnerEmail.Contains('@')
            || string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < MinPasswordLength
            || string.IsNullOrWhiteSpace(request.FunctionalCurrencyCode))
        {
            throw new AppValidationException("invalid registration payload");
        }

        var slug = request.TenantSlug.ToLowerInvariant();
        if (_db.Set<Tenants>().Any(t => t.Slug == slug))
        {
            throw new ConflictException("tenant slug already exists");
        }

        var currencyCode = request.FunctionalCurrencyCode.ToUpperInvariant();
        if (!_currencyValidator.IsSupported(currencyCode))
        {
            throw new AppValidationException("unknown functional currency");
        }

        var now = _clock.UtcNow;
        var tenant = new Tenants
        {
            Name = request.TenantName.Trim(),
            Slug = slug,
            FunctionalCurrencyCode = currencyCode,
            IsActive = true,
            Status = 1,
            VerificationStatus = 0,
            AverageRating = 0,
            ReviewCount = 0,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Add(tenant);
        await _db.SaveChangesAsync(cancellationToken);

        var owner = new Users
        {
            TenantId = tenant.Id,
            Username = request.OwnerUsername.Trim(),
            Email = request.OwnerEmail.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = "Owner",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Add(owner);
        await _db.SaveChangesAsync(cancellationToken);

        // قالب الحسابات + الفترة + التصنيفات (02 §11)
        await _tenantProvisioner.ProvisionAsync(tenant.Id, cancellationToken);

        // المالك يتجاوز كل الصلاحيات — لا صفوف UserPermissions
        var tokens = _tokenService.CreateTokens(owner, Array.Empty<string>(), tenant.Id);
        await StoreRefreshTokenAsync(owner, tokens, cancellationToken);
        return ToTokenResponse(tokens);
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.TenantSlug) || string.IsNullOrWhiteSpace(request.Username))
        {
            throw new AppValidationException("invalid login payload");
        }

        var slug = request.TenantSlug.ToLowerInvariant();
        var tenant = _db.Set<Tenants>().FirstOrDefault(t => t.Slug == slug)
            ?? throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "invalid credentials");

        if (!tenant.IsActive)
        {
            throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "tenant inactive");
        }

        var user = _db.Set<Users>().FirstOrDefault(u => u.TenantId == tenant.Id && u.Username == request.Username)
            ?? throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "invalid credentials");

        if (!user.IsActive || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "invalid credentials");
        }

        var permissions = GetPermissionsIds(user.Id);
        var tokens = _tokenService.CreateTokens(user, permissions, tenant.Id);
        await StoreRefreshTokenAsync(user, tokens, cancellationToken);
        return ToTokenResponse(tokens);
    }

    public async Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new AppValidationException("invalid refresh payload");
        }

        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("authenticated user required");

        var user = _db.Set<Users>().FirstOrDefault(u => u.Id == userId)
            ?? throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "invalid refresh token");

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);
        if (user.RefreshToken != hash || user.RefreshTokenExpiry is null || user.RefreshTokenExpiry <= _clock.UtcNow)
        {
            throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "invalid or expired refresh token");
        }

        // التدوير: رفض الرمز القديم وإصدار جديد
        var permissions = GetPermissionsIds(user.Id);
        var tokens = _tokenService.CreateTokens(user, permissions, user.TenantId);
        await StoreRefreshTokenAsync(user, tokens, cancellationToken);
        return ToTokenResponse(tokens);
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("authenticated user required");
        var user = _db.Set<Users>().FirstOrDefault(u => u.Id == userId)
            ?? throw new NotFoundException("user not found");

        user.RefreshToken = null;
        user.RefreshTokenExpiry = null;
        user.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < MinPasswordLength)
        {
            throw new AppValidationException("new password too short");
        }

        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("authenticated user required");
        var user = _db.Set<Users>().FirstOrDefault(u => u.Id == userId)
            ?? throw new NotFoundException("user not found");

        if (!_passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new AppException(ErrorCodes.Unauthorized, HttpStatus.Unauthorized, "invalid credentials");
        }

        user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        user.RefreshToken = null;
        user.RefreshTokenExpiry = null;
        user.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<MeResponse> MeAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("authenticated user required");
        var user = _db.Set<Users>().FirstOrDefault(u => u.Id == userId)
            ?? throw new NotFoundException("user not found");

        var tenant = _db.Set<Tenants>().FirstOrDefault(t => t.Id == user.TenantId);
        var permissions = GetPermissionsIds(user.Id);
        return Task.FromResult(new MeResponse(
            user.Id,
            user.Username,
            user.Email,
            user.Role,
            user.TenantId,
            tenant?.Name,
            tenant?.FunctionalCurrencyCode,
            permissions));
    }

    private IReadOnlyList<string> GetPermissionsIds(long userId)
    {
        var permissionIds = _db.Set<UserPermissions>()
            .Where(up => up.UserId == userId)
            .Select(up => up.PermissionId);
        return _db.Set<Permissions>()
            .Where(p => permissionIds.Contains(p.Id))
            .Select(p => p.Code)
            .ToList();
    }

    private async Task StoreRefreshTokenAsync(Users user, TokenIssueResult tokens, CancellationToken cancellationToken)
    {
        user.RefreshToken = tokens.RefreshTokenHash;
        user.RefreshTokenExpiry = tokens.RefreshTokenExpiry;
        user.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static TokenResponse ToTokenResponse(TokenIssueResult tokens) =>
        new(tokens.AccessToken, tokens.RefreshToken, tokens.RefreshTokenExpiry, tokens.ExpiresInSeconds);
}
