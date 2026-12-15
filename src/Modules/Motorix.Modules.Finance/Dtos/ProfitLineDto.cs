namespace Motorix.Modules.Finance.Dtos;

/// <summary>سطر ربح لبيع واحد — snapshot تاريخي + تعديلات ما بعد البيع منفصلة.</summary>
public sealed record ProfitLineDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    long CarId,
    decimal Revenue,
    decimal CogsSnapshot,
    decimal GrossProfitSnapshot,
    decimal PostSaleAdjustments,
    decimal AdjustedProfit);
