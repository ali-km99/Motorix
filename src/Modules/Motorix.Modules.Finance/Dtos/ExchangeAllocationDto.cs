namespace Motorix.Modules.Finance.Dtos;

public sealed record ExchangeAllocationDto(
    long Id,
    int TargetType,
    long? TargetCarId,
    long? TargetDocumentId,
    decimal AllocatedReceivedUnits,
    string? Notes);
