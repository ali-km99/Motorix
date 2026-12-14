using Motorix.BuildingBlocks.Constants;

namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>ترقيم المستندات الموحّد — (TenantId, DocType) → رقم تسلسلي (02 §10).</summary>
public interface IDocumentNumbering
{
    /// <summary>يُرجع الرقم التالي لهذه السلسلة (يبدأ من 1) ضمن المستأجر.</summary>
    Task<long> GetNextAsync(long tenantId, DocType docType, CancellationToken cancellationToken = default);

    /// <summary>يُرجع الرقم التالي لسلسلة رقمية خام (مثل ترقيم القيود — ليست DocType).</summary>
    Task<long> GetNextRawAsync(long tenantId, int seriesKey, CancellationToken cancellationToken = default);
}
