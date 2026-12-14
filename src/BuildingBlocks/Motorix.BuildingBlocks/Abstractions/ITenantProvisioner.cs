namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>تجهيز بيانات المستأجر الجديد (قالب الحسابات + الفترة + التصنيفات — 02 §11).</summary>
public interface ITenantProvisioner
{
    Task ProvisionAsync(long tenantId, CancellationToken cancellationToken = default);
}
