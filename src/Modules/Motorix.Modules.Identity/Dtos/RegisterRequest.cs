namespace Motorix.Modules.Identity.Dtos;

/// <summary>تسجيل معرض جديد: بيانات المعرض + المالك (العملة الإلزامية OD/IAS 21).</summary>
public sealed record RegisterRequest(
    string TenantName,
    string TenantSlug,
    string FunctionalCurrencyCode,
    string OwnerUsername,
    string OwnerEmail,
    string Password);
