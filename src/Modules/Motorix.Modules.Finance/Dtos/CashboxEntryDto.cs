namespace Motorix.Modules.Finance.Dtos;

public sealed record CashboxEntryDto(
    long Id,
    long CashboxId,
    long DocumentId,
    int Direction,
    decimal Amount,
    long? CounterEntryId,
    long SequenceNo,
    DateTime OccurredAt,
    string? Notes);
