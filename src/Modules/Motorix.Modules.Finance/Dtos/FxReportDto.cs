namespace Motorix.Modules.Finance.Dtos;

/// <summary>تقرير فروقات العملة لفترة (07 §8): محققة (6200) وغير محققة (6300).</summary>
public sealed record FxReportDto(
    DateTime From,
    DateTime To,
    decimal RealizedFx,
    decimal UnrealizedFx);
