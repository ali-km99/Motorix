namespace Motorix.Modules.Platform.Dtos;

/// <summary>دفعة اشتراك على فاتورة.</summary>
public sealed record PaymentDto(
    long Id,
    long InvoiceId,
    int Method,
    decimal Amount,
    int Status,
    string? TransactionReference,
    string? Notes,
    long? RecordedByUserId,
    DateTime CreatedAt);
