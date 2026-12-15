namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// مواصفة توزيع على سيارة: Manual يأخذ Amount، وByCount/ByWeight/ByVolume تأخذ Weight،
/// وByRatio تأخذ Ratio (مجموعها 1)، وEqual/ByPurchaseValue تُشتق أوزانها (07 §5.2).
/// </summary>
public sealed record CostAllocationSpec(
    long CarId,
    decimal? Amount,
    decimal? Weight,
    decimal? Ratio,
    string? Notes);
