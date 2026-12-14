using System.Security.Claims;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.BuildingBlocks.Auth;

/// <summary>المستخدم الحالي من ادعاءات JWT. المالك (Owner) و PlatformAdmin يتجاوزان كل الصلاحيات.</summary>
public sealed class ClaimsCurrentUser : ICurrentUser
{
    private readonly ClaimsPrincipal? _principal;

    public ClaimsCurrentUser(ClaimsPrincipal? principal)
    {
        _principal = principal;
    }

    public long? UserId =>
        long.TryParse(_principal?.FindFirst("sub")?.Value, out var id) ? id : null;

    public string? Role => _principal?.FindFirst("role")?.Value;

    public long RequireUserId() =>
        UserId ?? throw new ForbiddenException("authenticated user required");

    public bool HasPermission(string code)
    {
        if (_principal?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var role = _principal.FindFirst("role")?.Value;
        if (role is "Owner" or "PlatformAdmin")
        {
            return true;
        }

        return _principal.FindAll("permission").Any(c => c.Value == code);
    }
}
