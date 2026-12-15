namespace Motorix.Modules.Finance.Dtos;

/// <summary>سطر «من أين جاء كل مبلغ» (07 §8.1) — دفتر مكوّنات تكلفة السيارة.</summary>
public sealed record CostComponentDto(
    long Id,
    int ComponentClass,
    long SourceDocumentId,
    string? SourceDocNumber,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal RecognitionRate,
    decimal FunctionalAmount,
    DateTime RecognizedAt,
    bool IsReversed);
