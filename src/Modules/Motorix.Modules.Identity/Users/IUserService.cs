using Motorix.Modules.Identity.Dtos;

namespace Motorix.Modules.Identity.Management;

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);

    Task<UserDto> UpdateAsync(long userId, UpdateUserRequest request, CancellationToken cancellationToken = default);

    Task DeactivateAsync(long userId, CancellationToken cancellationToken = default);
}
