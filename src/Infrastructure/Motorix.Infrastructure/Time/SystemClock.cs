using Motorix.BuildingBlocks.Abstractions;

namespace Motorix.Infrastructure.Time;

/// <summary>الساعة النظامية — UTC دائماً.</summary>
public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
