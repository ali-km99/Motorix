using Motorix.BuildingBlocks.Abstractions;

namespace Motorix.Tests;

/// <summary>ملف مستأجر وهمي — العملة الوظيفية قابلة للتثبيت في الاختبارات.</summary>
public sealed class FakeTenantProfile : ITenantProfile
{
    public FakeTenantProfile(string functionalCurrencyCode = "LYD")
    {
        FunctionalCurrencyCode = functionalCurrencyCode;
    }

    public string FunctionalCurrencyCode { get; }
}
