namespace Motorix.Modules.Platform.Dtos;

/// <summary>اشتراك مستأجر (خطة + حالة + تواريخ).</summary>
public sealed record SubscriptionDto(
    long Id,
    long TenantId,
    long PlanId,
    string PlanCode,
    string PlanName,
    bool IsActive,
    DateTime StartedAt,
    DateTime? EndedAt);
