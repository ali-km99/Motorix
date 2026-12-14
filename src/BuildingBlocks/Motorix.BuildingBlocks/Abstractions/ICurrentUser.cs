namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>المستخدم الحالي من JWT — يُطبَّق في المرحلة 1.</summary>
public interface ICurrentUser
{
    long? UserId { get; }

    /// <summary>دور المستخدم (Owner/PlatformAdmin/Staff) — لحارس الأدوار (قرار 4 — ملحق 9).</summary>
    string? Role { get; }

    bool HasPermission(string code);

    /// <summary>يرفع ForbiddenException إذا لم يكن هناك مستخدم مصادق.</summary>
    long RequireUserId();
}
