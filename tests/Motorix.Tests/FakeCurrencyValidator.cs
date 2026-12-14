using Motorix.BuildingBlocks.Abstractions;

namespace Motorix.Tests;

/// <summary>متحقق عملات وهمي — يقبل LYD/USD/KRW/JPY مثل بذور النظام.</summary>
public sealed class FakeCurrencyValidator : ICurrencyValidator
{
    private static readonly string[] Supported = { "LYD", "USD", "EUR", "KRW", "JPY", "CNY", "AED", "SAR", "TND" };

    public bool IsSupported(string currencyCode) => Supported.Contains(currencyCode.ToUpperInvariant());
}
