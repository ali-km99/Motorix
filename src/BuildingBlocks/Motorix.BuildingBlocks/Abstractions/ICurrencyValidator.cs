namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>التحقق من دعم العملة في Currencies (مرجعية مالية — تنفيذها في Infrastructure).</summary>
public interface ICurrencyValidator
{
    bool IsSupported(string currencyCode);
}
