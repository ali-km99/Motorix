using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Maintenance;

/// <summary>مراكز الصيانة (07 §7) — لكل مركز وجه مالي (مورد ذو التزام) ودفعات عبر المحرك.</summary>
public interface IMaintenanceCenterService
{
    Task<MaintenanceCenterDto> CreateAsync(CreateMaintenanceCenterRequest request, CancellationToken cancellationToken = default);

    Task<MaintenanceCenterDto> GetAsync(long centerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaintenanceCenterDto>> ListAsync(CancellationToken cancellationToken = default);
}
