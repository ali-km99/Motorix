namespace Motorix.Modules.Finance.Dtos;

/// <summary>دفعة مورد (direction=0 صرف) — إسنادات اختيارية؛ غير المسدَّد = دفعة مقدمة (IAS 21 — لا تُعاد تقييمها).</summary>
public sealed record CreatePaymentRequest(
    long SupplierId,
    long CashboxId,
    decimal Amount,
    IReadOnlyList<PaymentApplicationSpec>? Applications,
    DateTime? OccurredAt,
    string? Notes);
