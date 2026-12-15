namespace Motorix.Modules.Finance.Dtos;

/// <summary>تحصيل من عميل (direction=in — docs/10 §2.6): إسناد اختياري للبيع أو للقسط.</summary>
public sealed record CreateCollectionRequest(
    long CustomerId,
    long CashboxId,
    decimal Amount,
    IReadOnlyList<PaymentApplicationSpec>? Applications,
    DateTime? OccurredAt,
    string? Notes);
