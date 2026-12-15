namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>طلب توثيق معرض (ملاحظات + مستندات إلزامية واحدة على الأقل).</summary>
public sealed record SubmitVerificationRequest(string? Notes, IReadOnlyList<VerificationDocumentSpec> Documents);
