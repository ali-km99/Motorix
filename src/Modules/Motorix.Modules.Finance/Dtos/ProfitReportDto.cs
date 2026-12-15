namespace Motorix.Modules.Finance.Dtos;

/// <summary>تقرير أرباح فترة (07 §8.2): إيراد − COGS snapshot = الربح الخام؛
/// وما بعد البيع سطور منفصلة في «الربح المعدَّل» (لا يلمس snapshot التاريخي).</summary>
public sealed record ProfitReportDto(
    DateTime From,
    DateTime To,
    decimal Revenue,
    decimal CogsSnapshots,
    decimal GrossProfit,
    decimal PostSaleAdjustments,
    decimal AdjustedProfit,
    decimal RealizedFx,
    decimal OperatingExpenses,
    decimal NetProfit,
    IReadOnlyList<ProfitLineDto> Sales);
