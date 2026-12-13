namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>المستخدم الحالي من JWT — يُطبَّق في المرحلة 1.</summary>
public interface ICurrentUser
{
    long? UserId { get; }

    bool HasPermission(string code);
}
