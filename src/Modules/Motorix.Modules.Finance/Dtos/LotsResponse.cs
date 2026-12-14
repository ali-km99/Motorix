namespace Motorix.Modules.Finance.Dtos;

/// <summary>سجل لوتات الخزينة + معدل MWA المشتق.</summary>
public sealed record LotsResponse(
    long CashboxId,
    decimal MwaBookRate,
    decimal ActiveUnits,
    decimal ActiveBookCost,
    IReadOnlyList<LotDto> Lots);
