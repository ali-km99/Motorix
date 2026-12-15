namespace Motorix.BuildingBlocks.Subscriptions;

/// <summary>
/// حارس حدود الاشتراك (docs/01 §3.6 — «فرض الحدود فعلياً 403 عند التجاوز»).
/// تُنفَّذ في وحدة المنصة (Platform) — الوحدات المستهلكة لا تعرف إلا هذا العقد.
/// البلا اشتراك = بلا حدود (fail-open)؛ المعارض الحقيقية تحصل على «أساسية» عند Provision.
/// </summary>
public interface ISubscriptionGuard
{
    /// <summary>هل تشمل خطة المستأجر الميزة (أيقونة منطقية)؟</summary>
    bool HasFeature(long tenantId, string featureCode);

    /// <summary>المستأجرون الذين تشمل خططهم الميزة — للتصفية الدفعية.</summary>
    IReadOnlySet<long> TenantsWithFeature(IReadOnlyCollection<long> tenantIds, string featureCode);

    /// <summary>يرفع 403 إذا كانت الميزة غير مشمولة في الخطة.</summary>
    void EnsureFeature(long tenantId, string featureCode);

    /// <summary>يرفع 403 إذا تجاوز الاستخدام الحد الرقمي (-1 = غير محدود؛ بلا اشتراك = بلا حد).</summary>
    void EnsureWithinLimit(long tenantId, string featureCode, long usedCount);
}
