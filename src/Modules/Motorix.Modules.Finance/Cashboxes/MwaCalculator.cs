using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Cashboxes;

/// <summary>
/// MWA موحد لكل خزينة (OD-4): المعدل = مجموع القيم الوظيفية الواردة ÷ مجموع الوحدات الواردة
/// على اللوتات ذات المصدر غير المُعكس — مشتق دائماً (MwaBookRate cache فقط).
/// المنصرفات تُخصم بقيمة MWA الدفترية؛ الضرب يتم هنا في C# بـ decimal (07 §10).
/// </summary>
public static class MwaCalculator
{
    /// <summary>المعدل المرجّح من لوتات نشطة (المصدر غير مُعكس) — 0 بلا واردات.</summary>
    public static decimal ComputeRate(IEnumerable<CurrencyLots> activeLots)
    {
        var units = activeLots.Sum(l => l.UnitsReceived);
        if (units <= 0)
        {
            return 0;
        }

        var bookCost = activeLots.Sum(l => l.BookCostFunctional);
        return FinancialPrecision.RoundRate(bookCost / units);
    }

    /// <summary>القيمة الدفترية لمبلغ منصرف بعملة الخزينة عند معدل MWA.</summary>
    public static decimal BookValue(decimal amount, decimal mwaRate) =>
        FinancialPrecision.RoundAmount(amount * mwaRate);
}
