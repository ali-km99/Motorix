namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>تقديم بلاغ (زائر بلا توكن — هاتف/بريد اختياريان للتواصل).</summary>
public sealed record SubmitReportRequest(int Reason, string? Details, string? ReporterPhone, string? ReporterEmail);
