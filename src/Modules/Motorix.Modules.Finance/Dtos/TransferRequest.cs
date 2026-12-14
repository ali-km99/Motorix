namespace Motorix.Modules.Finance.Dtos;

/// <summary>تحويل بين خزائنتين بنفس العملة فقط (بين عملتين = صرافة).</summary>
public sealed record TransferRequest(
    long FromCashboxId,
    long ToCashboxId,
    decimal Amount,
    DateTime? OccurredAt,
    string? Notes);
