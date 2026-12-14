namespace Motorix.Modules.Identity.Auth;

/// <summary>إعدادات JWT (01 §4): Access 60 دقيقة + Refresh 7 أيام مع تدوير.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "Motorix";

    public string Audience { get; set; } = "MotorixClients";

    public string SecretKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 60;

    public int RefreshTokenDays { get; set; } = 7;
}
