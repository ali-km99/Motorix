using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;

namespace Motorix.Modules.Finance.Costs;

/// <summary>
/// حاسبة التوزيعات (07 §5.2/§5.3): 7 طرق، صفر مسموح، وأكبر باقٍ حتى 4 خانات
/// بحيث يطابق مجموع التوزيعات المستند بالضبط في العملتين.
/// </summary>
public static class CostAllocationsCalculator
{
    public const int Manual = 0;
    public const int Equal = 1;
    public const int ByPurchaseValue = 2;
    public const int ByCount = 3;
    public const int ByWeight = 4;
    public const int ByVolume = 5;
    public const int ByRatio = 6;

    /// <summary>توزيع مبلغ على أوزان بطريقة أكبر باقٍ (4dp) — المجموع يطابق المبلغ تماماً.</summary>
    public static List<decimal> Distribute(decimal total, IReadOnlyList<decimal> weights)
    {
        var weightSum = weights.Sum();
        if (weightSum <= 0)
        {
            throw new AppValidationException("allocation weights must have a positive total");
        }

        var shares = new List<decimal>();
        var remainders = new List<(int Index, decimal Fraction)>();
        var assigned = 0m;
        for (var i = 0; i < weights.Count; i++)
        {
            var raw = total * weights[i] / weightSum;
            var truncated = FinancialPrecision.RoundAmount(Math.Floor(raw * 10000m) / 10000m);
            shares.Add(truncated);
            assigned += truncated;
            remainders.Add((i, FinancialPrecision.RoundAmount(raw - truncated)));
        }

        // الباقية بوحدات 0.0001 تُوزَّع على أكبر الأجزاء الكسرية (فالترتيب الثابت لحالة التعادل)
        var leftoverUnits = (int)Math.Round((total - assigned) * 10000m, MidpointRounding.AwayFromZero);
        foreach (var item in remainders.OrderByDescending(r => r.Fraction).ThenBy(r => r.Index))
        {
            if (leftoverUnits <= 0)
            {
                break;
            }

            shares[item.Index] += 0.0001m;
            leftoverUnits -= 1;
        }

        return shares;
    }
}
