namespace Motorix.Modules.Finance.Dtos;

public sealed record InstallmentSpec(
    DateTime DueDate,
    decimal OriginalAmount,
    string? Notes);
