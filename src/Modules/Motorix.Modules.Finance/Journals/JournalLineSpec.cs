namespace Motorix.Modules.Finance.Journals;

/// <summary>مواصفة سطر قيد قبل التحقق من التوازن وإنشائه.</summary>
public sealed record JournalLineSpec(
    long AccountId,
    decimal Debit,
    decimal Credit,
    string CurrencyCode,
    decimal OriginalAmount,
    string? Memo,
    long? CashboxId,
    long? SupplierId,
    long? CustomerId,
    long? CarId);
