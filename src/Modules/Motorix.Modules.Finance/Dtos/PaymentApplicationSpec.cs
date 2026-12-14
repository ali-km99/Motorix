namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// إسند دفعة: AppliedOriginal بعملة الدفعة (ما سُدِّد فعلياً) و
/// AppliedFunctional = الخصم من الالتزام بالقيمة المحمَّلة (07 §4.2 — السداد لا ينشئ تكلفة).
/// </summary>
public sealed record PaymentApplicationSpec(
    long TargetDocumentId,
    long? TargetInstallmentId,
    decimal AppliedOriginal,
    decimal AppliedFunctional,
    string? Notes);
