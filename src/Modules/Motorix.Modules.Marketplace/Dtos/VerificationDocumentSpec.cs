namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>مستند توثيق ضمن الطلب (نوع + رابط الملف).</summary>
public sealed record VerificationDocumentSpec(string DocumentType, string FileUrl);
