namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>طلب توثيق للمراجعة — يشمل المستندات وسبب الرفض.</summary>
public sealed record VerificationRequestDto(
    long Id,
    long TenantId,
    int Status,
    string? Notes,
    string? RejectionReason,
    DateTime SubmittedAt,
    DateTime? ReviewedAt,
    IReadOnlyList<VerificationDocumentDto> Documents);
