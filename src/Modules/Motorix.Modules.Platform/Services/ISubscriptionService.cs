using Motorix.Modules.Platform.Dtos;

namespace Motorix.Modules.Platform.Services;

/// <summary>اشتراكات المستأجرين: إسناد خطة، إنهاء، تفعيل تلقائي بعد الدفع (docs/01 §3.6).</summary>
public interface ISubscriptionService
{
    /// <summary>إسناد خطة لمستأجر (منصة) — ينهي الاشتراك النشط السابق ويبدأ الجديد فوراً.</summary>
    Task<SubscriptionDto> AssignAsync(long tenantId, long planId, CancellationToken ct);

    /// <summary>إنهاء اشتراك نشط.</summary>
    Task<SubscriptionDto> EndAsync(long subscriptionId, CancellationToken ct);

    /// <summary>الاشتراك النشط لمستأجر (للإدارة) — null إذا لا يوجد.</summary>
    Task<SubscriptionDto?> GetForTenantAsync(long tenantId, CancellationToken ct);

    /// <summary>الاشتراك النشط للمستأجر الحالي.</summary>
    Task<SubscriptionDto?> GetMyAsync(CancellationToken ct);

    /// <summary>التفعيل التلقائي بعد سداد فاتورة — يضمن اشتراكاً نشطاً بالخطة المدفوعة.</summary>
    Task<SubscriptionDto> ActivateForTenantAsync(long tenantId, long planId, CancellationToken ct);
}
