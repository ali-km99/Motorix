namespace Motorix.Modules.Finance.Dtos;

/// <summary>رصيد مورد مشتق (07 §4.2): التزامات − إسندات — لا يُخزن أبداً.</summary>
public sealed record SupplierBalanceDto(
    long SupplierId,
    string Name,
    decimal ObligationsFunctional,
    decimal PaidFunctional,
    decimal RemainingFunctional);
