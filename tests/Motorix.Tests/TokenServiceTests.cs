using System.IdentityModel.Tokens.Jwt;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Entities;
using Motorix.Infrastructure.Time;

namespace Motorix.Tests;

/// <summary>JWT: ادعاءات خام + Access 60 دقيقة + Refresh مجزوء بـ SHA-256.</summary>
public class TokenServiceTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "Motorix",
        Audience = "MotorixClients",
        SecretKey = "unit-test-secret-key-with-at-least-32-characters",
        AccessTokenMinutes = 60,
        RefreshTokenDays = 7,
    };

    private static Users NewUser() => new()
    {
        Id = 42,
        TenantId = 7,
        Username = "sara",
        Email = "sara@example.com",
        PasswordHash = "x",
        Role = "Staff",
        IsActive = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow,
    };

    [Fact]
    public void CreateTokens_CarriesRawClaims()
    {
        var service = new TokenService(Options, new SystemClock());
        var result = service.CreateTokens(NewUser(), new[] { "CarsView", "SalesView" }, 7);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);
        Assert.Equal("42", jwt.Claims.Single(c => c.Type == "sub").Value);
        Assert.Equal("7", jwt.Claims.Single(c => c.Type == "tenantId").Value);
        Assert.Equal("Staff", jwt.Claims.Single(c => c.Type == "role").Value);
        Assert.Equal(2, jwt.Claims.Count(c => c.Type == "permission"));
    }

    [Fact]
    public void CreateTokens_AccessTokenLastsSixtyMinutes()
    {
        var service = new TokenService(Options, new SystemClock());
        var result = service.CreateTokens(NewUser(), Array.Empty<string>(), 7);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);
        var lifetime = jwt.ValidTo - jwt.ValidFrom;
        Assert.InRange(lifetime.TotalMinutes, 59.9, 60.1);
        Assert.Equal(3600, result.ExpiresInSeconds);
    }

    [Fact]
    public void HashRefreshToken_IsSha256Hex_AndDeterministic()
    {
        var service = new TokenService(Options, new SystemClock());
        var hash = service.HashRefreshToken("abc");
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, service.HashRefreshToken("abc"));
        Assert.NotEqual(hash, service.HashRefreshToken("abd"));
    }

    [Fact]
    public void CreateTokens_RefreshExpiryInSevenDays()
    {
        var service = new TokenService(Options, new SystemClock());
        var result = service.CreateTokens(NewUser(), Array.Empty<string>(), 7);
        var delta = result.RefreshTokenExpiry - DateTime.UtcNow;
        Assert.InRange(delta.TotalDays, 6.9, 7.1);
    }
}
