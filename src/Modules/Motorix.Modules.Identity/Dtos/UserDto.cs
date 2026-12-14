namespace Motorix.Modules.Identity.Dtos;

public sealed record UserDto(
    long Id,
    string Username,
    string Email,
    string Role,
    bool IsActive,
    IReadOnlyList<string> Permissions,
    DateTime CreatedAt);
