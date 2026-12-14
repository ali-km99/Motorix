namespace Motorix.Modules.Identity.Dtos;

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime RefreshTokenExpiry,
    long ExpiresInSeconds);
