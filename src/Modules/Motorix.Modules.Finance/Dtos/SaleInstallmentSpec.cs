namespace Motorix.Modules.Finance.Dtos;

/// <summary>قسط بيع (OD-5): تاريخ استحقاق + مبلغ بعملة البيع — المجموع = مبلغ البيع.</summary>
public sealed record SaleInstallmentSpec(
    DateTime DueDate,
    decimal OriginalAmount,
    string? Notes);
