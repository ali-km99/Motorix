namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>معالجة بلاغ: investigate (تحقيق) / withdraw (سحب الإعلان) / reject (رفض).</summary>
public sealed record HandleReportRequest(string Action, string? ResolutionNotes);
