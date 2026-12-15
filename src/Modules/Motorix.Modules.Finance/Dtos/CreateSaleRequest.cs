namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// طلب بيع سيارة (docs/10 §2.6): فوري (خزينة) أو آجل (عميل) أو بأقساط (OD-5)؛
/// snapshot COGS وGrossProfit عند الترحيل لا يتحركان بعده.
/// </summary>
public sealed record CreateSaleRequest(
    long CarId,
    long CustomerId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    DateTime? DocDate,
    DateTime? DueDate,
    decimal? RecognitionRate,
    IReadOnlyList<SaleInstallmentSpec>? Installments,
    string? Notes);
