namespace Motorix.Modules.Finance.Dtos;

/// <summary>أقساط مستند (OD-5) — أساس Aging وإسند الدفعات للقسط بعينه.</summary>
public sealed record CreateInstallmentsRequest(
    long TargetDocumentId,
    IReadOnlyList<InstallmentSpec> Entries);
