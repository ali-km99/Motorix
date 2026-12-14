using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Payments;

/// <summary>أقساط المستندات (OD-5) — تواريخ الاستحقاق + إسند الدفعات لقسط بعينه.</summary>
public interface IInstallmentService
{
    Task<IReadOnlyList<InstallmentDto>> CreateAsync(CreateInstallmentsRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InstallmentDto>> GetAsync(long targetDocumentId, CancellationToken cancellationToken = default);
}
