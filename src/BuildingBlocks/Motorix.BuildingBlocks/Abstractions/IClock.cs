namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>مصدر الوقت — كل التواريخ المالية بصيغة UTC (02 §12).</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
