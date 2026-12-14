using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.Tests;

/// <summary>مستخدم حالي وهمي للاختبارات.</summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    private readonly long? _userId;

    public FakeCurrentUser(long? userId)
    {
        _userId = userId;
    }

    public long? UserId => _userId;

    public long RequireUserId() =>
        _userId ?? throw new ForbiddenException("user required");

    public bool HasPermission(string code) => _userId.HasValue;
}
