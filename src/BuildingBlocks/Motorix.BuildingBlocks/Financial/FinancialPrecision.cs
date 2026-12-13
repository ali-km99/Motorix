namespace Motorix.BuildingBlocks.Financial;

/// <summary>
/// قواعد الدقة المالية (07 §10 — المطلب §11):
/// مبالغ decimal(19,4) · أسعار decimal(19,8) · نسب decimal(9,6)، تقريب AwayFromZero.
/// </summary>
public static class FinancialPrecision
{
    public const int AmountScale = 4;
    public const int RateScale = 8;
    public const int RatioScale = 6;

    public static decimal RoundAmount(decimal value) =>
        Math.Round(value, AmountScale, MidpointRounding.AwayFromZero);

    public static decimal RoundRate(decimal value) =>
        Math.Round(value, RateScale, MidpointRounding.AwayFromZero);

    public static decimal RoundRatio(decimal value) =>
        Math.Round(value, RatioScale, MidpointRounding.AwayFromZero);

    /// <summary>يتحقق أن القيمة محفوظة بالدقة المطلوبة (يُستدعى قبل الترحيل).</summary>
    public static bool HasScale(decimal value, int scale) =>
        decimal.Round(value, scale) == value;
}
