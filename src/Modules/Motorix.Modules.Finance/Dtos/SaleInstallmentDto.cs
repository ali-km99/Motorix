namespace Motorix.Modules.Finance.Dtos;

/// <summary>عرض قسط بيع مع المسدَّد والمتبقي (مشتق من الإسندات).</summary>
public sealed record SaleInstallmentDto(
    long InstallmentId,
    int LineNo,
    DateTime DueDate,
    decimal OriginalAmount,
    decimal FunctionalAmount,
    decimal PaidFunctional,
    decimal OutstandingFunctional,
    string? Notes);
