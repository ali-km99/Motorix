namespace Motorix.Modules.Finance.Dtos;

public sealed record InstallmentDto(
    long Id,
    long TargetDocumentId,
    int LineNo,
    DateTime DueDate,
    decimal OriginalAmount,
    decimal FunctionalAmount,
    string? Notes);
