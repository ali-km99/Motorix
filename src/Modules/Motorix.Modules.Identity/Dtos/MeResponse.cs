namespace Motorix.Modules.Identity.Dtos;

/// <summary>هوية المستخدم الحالي + صلاحياته. لا يُعاد TenantId كسلسلة خارج الطلب أبداً.</summary>
public sealed record MeResponse(
    long UserId,
    string Username,
    string Email,
    string Role,
    long? TenantId,
    string? TenantName,
    string? FunctionalCurrencyCode,
    IReadOnlyList<string> Permissions);
