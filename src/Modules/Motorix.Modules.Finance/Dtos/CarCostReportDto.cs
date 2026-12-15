namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// التقرير المزدوج (07 §8.3 — OD-4): التكلفة المحاسبية (LandedCost) + التكلفة النقدية الفعلية
/// + جسر فروقات العملة/التوقيت = التفسير — لا تضارب أبداً.
/// </summary>
public sealed record CarCostReportDto(
    long CarId,
    decimal LandedCost,
    decimal ActualCashCost,
    decimal FxBridge,
    IReadOnlyList<CostComponentDto> Components);
