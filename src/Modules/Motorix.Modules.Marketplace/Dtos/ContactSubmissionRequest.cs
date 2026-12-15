namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>نموذج تواصل مُرسَل من صفحة المشاركة.</summary>
public sealed record ContactSubmissionRequest(string Name, string Phone, string Message);
