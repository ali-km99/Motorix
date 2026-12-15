namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>مستند توثيق مُخزَّن (نوع + رابط الملف).</summary>
public sealed record VerificationDocumentDto(long Id, string DocumentType, string FileUrl);
