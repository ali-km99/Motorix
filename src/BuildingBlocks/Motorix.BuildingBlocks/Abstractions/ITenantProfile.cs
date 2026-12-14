namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>ملف المستأجر المالي — العملة الوظيفية قاعدة لكل التقييمات.</summary>
public interface ITenantProfile
{
    /// <summary>العملة الوظيفية للمستأجر الحالي (Tenants.FunctionalCurrencyCode).</summary>
    string FunctionalCurrencyCode { get; }
}
