namespace Motorix.Modules.Identity.Dtos;

/// <summary>تسجيل الدخول بسطر المستأجر (UNIQUE (TenantId,Username) — لا يُستنتج من الاسم).</summary>
public sealed record LoginRequest(
    string TenantSlug,
    string Username,
    string Password);
