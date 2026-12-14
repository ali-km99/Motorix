namespace Motorix.Modules.Identity.Auth;

/// <summary>نتيجة إصدار التوكنات: الخام + مجزوءة التخزين للـ refresh.</summary>
public sealed record TokenIssueResult(
    string AccessToken,
    string RefreshToken,
    string RefreshTokenHash,
    DateTime RefreshTokenExpiry,
    long ExpiresInSeconds);
