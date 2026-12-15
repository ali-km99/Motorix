namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>بلاغ لعرض المشرف — يشمل بيانات المُبلِّغ (للمراجعة فقط).</summary>
public sealed record ReportDto(
    long Id,
    long CarId,
    long TenantId,
    int Reason,
    string? Details,
    string? ReporterPhone,
    string? ReporterEmail,
    int Status,
    string? ResolutionNotes,
    long? ReviewedByUserId,
    DateTime? ReviewedAt,
    DateTime CreatedAt);
