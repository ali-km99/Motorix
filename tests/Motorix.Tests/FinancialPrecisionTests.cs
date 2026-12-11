using Motorix.BuildingBlocks.Financial;

namespace Motorix.Tests;

public class FinancialPrecisionTests
{
    [Theory]
    [InlineData("2.00005", "2.0001")]
    [InlineData("-2.00005", "-2.0001")]
    [InlineData("2.00004999", "2.0000")]
    [InlineData("1.23456789", "1.2346")]
    public void RoundAmount_UsesAwayFromZero_AtScale4(string input, string expected)
    {
        Assert.Equal(decimal.Parse(expected), FinancialPrecision.RoundAmount(decimal.Parse(input)));
    }

    [Theory]
    [InlineData("1.000000005", "1.00000001")]
    [InlineData("0.123456784", "0.12345678")]
    public void RoundRate_UsesAwayFromZero_AtScale8(string input, string expected)
    {
        Assert.Equal(decimal.Parse(expected), FinancialPrecision.RoundRate(decimal.Parse(input)));
    }

    [Fact]
    public void RoundRatio_Scale6()
    {
        Assert.Equal(0.333333m, FinancialPrecision.RoundRatio(1m / 3m));
    }

    [Fact]
    public void HasScale_GuardsStoredPrecision()
    {
        Assert.True(FinancialPrecision.HasScale(12.3456m, 4));
        Assert.False(FinancialPrecision.HasScale(12.34567m, 4));
    }
}
