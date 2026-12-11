namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>
/// سياق المستأجر — المصدر الوحيد لـ TenantId هو JWT (لا يُقبل من العميل أبداً — 01 §3.1).
/// يُطبَّق في المرحلة 1 مع المصادقة.
/// </summary>
public interface ITenantContext
{
    long? TenantId { get; }

    bool HasTenant { get; }

    /// <summary>يرفع ForbiddenException إذا لم يكن هناك مستأجر.</summary>
    long RequireTenant();
}
