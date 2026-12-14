namespace Motorix.Modules.Identity.Dtos;

public sealed record CreateUserRequest(
    string Username,
    string Email,
    string Password,
    IReadOnlyList<string> Permissions);
