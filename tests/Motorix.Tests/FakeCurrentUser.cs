using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.Tests;

public sealed class FakeCurrentUser : ICurrentUser
{
    private readonly long? _userId;
    private readonly IReadOnlySet<string>? _permissions;

    public FakeCurrentUser(long? userId, string? role = null, IReadOnlySet<string>? permissions = null)
    {
        _userId = userId;
        Role = role;
        _permissions = permissions;
    }

    public long? UserId => _userId;

    public string? Role { get; }

    public long RequireUserId() =>
        _userId ?? throw new ForbiddenException("user required");

    public bool HasPermission(string code) =>
        _permissions is not null ? _permissions.Contains(code) : _userId.HasValue;
}
