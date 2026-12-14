namespace Motorix.Modules.Finance.Dtos;

/// <summary>رصيد افتتاحي: وحدات بعملة الخزينة + السعر التاريخي (1 للعملة الوظيفية).</summary>
public sealed record OpeningBalanceRequest(
    long CashboxId,
    decimal Amount,
    decimal Rate,
    DateTime? OccurredAt,
    string? Notes);
