namespace Motorix.Modules.Platform.Dtos;

/// <summary>فاتورة اشتراك — رقم تسلسلي لكل مستأجر (UNIQUE).</summary>
public sealed record InvoiceDto(
    long Id,
    string InvoiceNumber,
    long TenantId,
    long PlanId,
    decimal Amount,
    string Currency,
    int Status,
    DateTime DueDate,
    DateTime? PaidAt,
    string? Notes,
    DateTime CreatedAt);
