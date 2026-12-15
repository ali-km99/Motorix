namespace Motorix.Modules.Finance.Dtos;

public sealed record CostDocumentDto(
    long DocumentId,
    string DocNumber,
    DateTime DocDate,
    int Status,
    int CostType,
    int Treatment,
    long? SupplierId,
    long? CashboxId,
    string CurrencyCode,
    decimal OriginalAmount,
    decimal RecognitionRate,
    decimal FunctionalAmount,
    string? Notes,
    decimal OutstandingFunctional,
    IReadOnlyList<CostAllocationDto> Allocations);
