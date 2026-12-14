namespace Motorix.Modules.Finance.Dtos;

/// <summary>سطر شراء (سيارة/سطر) — سعر المعاملة عند الاعتراف لكل سطر (07 §4.1).</summary>
public sealed record PurchaseLineSpec(
    long CarId,
    string? Description,
    decimal OriginalAmount,
    decimal? RecognitionRate);
