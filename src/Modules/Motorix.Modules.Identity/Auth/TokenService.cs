using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Modules.Identity.Auth;

/// <summary>
/// إصدار JWT (Access 60 دقيقة) + Refresh opaque (7 أيام، مخزون كـ SHA-256، تدوير عند كل استخدام).
/// </summary>
public sealed class TokenService : ITokenService
{
    private readonly JwtOptions _options;
    private readonly IClock _clock;

    public TokenService(JwtOptions options, IClock clock)
    {
        _options = options;
        _clock = clock;
    }

    public TokenIssueResult CreateTokens(Users user, IReadOnlyList<string> permissions, long? tenantId)
    {
        var now = _clock.UtcNow;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString(CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("role", user.Role),
            new("username", user.Username),
        };
        if (tenantId.HasValue)
        {
            claims.Add(new Claim("tenantId", tenantId.Value.ToString(CultureInfo.InvariantCulture)));
        }

        claims.AddRange(permissions.Select(p => new Claim("permission", p)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            _options.Issuer,
            _options.Audience,
            claims,
            notBefore: now,
            expires: expires,
            signingCredentials: creds);
        var access = new JwtSecurityTokenHandler().WriteToken(token);

        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        return new TokenIssueResult(
            access,
            refresh,
            HashRefreshToken(refresh),
            now.AddDays(_options.RefreshTokenDays),
            (long)(expires - now).TotalSeconds);
    }

    public string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken))).ToLowerInvariant();
}
