namespace Motorix.Modules.Finance.Dtos;

public sealed record PaymentApplicationDto(
    long Id,
    long TargetDocumentId,
    long? TargetInstallmentId,
    decimal AppliedOriginal,
    decimal AppliedFunctional,
    string? Notes);
