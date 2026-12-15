namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// التقرير المزدوج للسيارة (07 §8.3 — OD-4/SC-47): التكلفة المحاسبية ↔ النقدية الفعلية
/// + عمود الجسر «فروقات العملة/التوقيت» = الفرق بالهوية الحتمية (لا تضارب أبداً).
/// </summary>
public sealed record CarCostReportDto(
    long CarId,
    decimal LandedCost,
    decimal ActualCashCost,
    decimal FxBridge,
    decimal AllocatedCashCost,
    decimal MwaConsumedCost,
    decimal UnpaidFunctional,
    IReadOnlyList<CostComponentDto> Components);
