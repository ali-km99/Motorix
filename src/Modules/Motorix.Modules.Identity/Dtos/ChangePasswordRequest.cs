namespace Motorix.Modules.Identity.Dtos;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
