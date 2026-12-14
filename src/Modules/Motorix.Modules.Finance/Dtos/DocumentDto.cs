using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Dtos;

/// <summary>مستند مالي (عرض).</summary>
public sealed record DocumentDto(
    long Id,
    int DocType,
    string DocNumber,
    DateTime DocDate,
    int Status,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal RecognitionRate,
    decimal FunctionalAmount,
    long? AccountingPeriodId,
    long? ReversalOfId,
    long? ReplacedById,
    string? CorrectionReason)
{
    public static DocumentDto From(FinancialDocuments doc) =>
        new(
            doc.Id,
            doc.DocType,
            doc.DocNumber,
            doc.DocDate,
            doc.Status,
            doc.CurrencyCode,
            doc.OriginalAmount,
            doc.RecognitionRate,
            doc.FunctionalAmount,
            doc.AccountingPeriodId,
            doc.ReversalOfId,
            doc.ReplacedById,
            doc.CorrectionReason);
}
