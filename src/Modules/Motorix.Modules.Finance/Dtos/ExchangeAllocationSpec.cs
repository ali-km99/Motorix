namespace Motorix.Modules.Finance.Dtos;

/// <summary>تخصيص اقتصادي عند الإنشاء (تتبع فقط — شرط للترأيس OD-1).</summary>
public sealed record ExchangeAllocationSpec(long? CarId, long? TargetDocumentId, int TargetType, decimal Units, string? Notes);
