namespace Motorix.Tests;

/// <summary>
/// OD-4: السيارة **بلا أي حقل تكلفة** — التكلفة تُسجَّل في Finance فقط
/// (VehicleCostComponents/LandedCost)، وإلا تُحتسب مرتين أو تُقرأ من مكانين.
/// </summary>
public class CarNoCostFieldTests
{
    [Fact]
    public void CarEntity_HasNoCostFields()
    {
        var propertyNames = typeof(Motorix.Modules.Dealer.Entities.Cars)
            .GetProperties()
            .Select(p => p.Name)
            .ToList();

        Assert.DoesNotContain("CostPrice", propertyNames);
        Assert.DoesNotContain("ShippingCost", propertyNames);
        Assert.DoesNotContain(propertyNames, name => name.Contains("Cost", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DealerEntities_HaveNoValuationFields()
    {
        var entityTypes = typeof(Motorix.Modules.Dealer.Entities.Cars).Assembly
            .GetTypes()
            .Where(t => t.Namespace == "Motorix.Modules.Dealer.Entities");

        foreach (var type in entityTypes)
        {
            foreach (var property in type.GetProperties())
            {
                Assert.False(
                    property.Name.Contains("Cost", StringComparison.OrdinalIgnoreCase),
                    $"{type.Name}.{property.Name} must not exist — vehicle cost lives in Finance (OD-4)");
                Assert.False(
                    property.Name.Contains("Landed", StringComparison.OrdinalIgnoreCase),
                    $"{type.Name}.{property.Name} must not exist — landed cost lives in Finance (OD-4)");
            }
        }
    }
}
