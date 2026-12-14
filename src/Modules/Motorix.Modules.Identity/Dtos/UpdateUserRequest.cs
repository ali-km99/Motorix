namespace Motorix.Modules.Identity.Dtos;

public sealed record UpdateUserRequest(
    string? Email,
    bool? IsActive,
    IReadOnlyList<string>? Permissions);
