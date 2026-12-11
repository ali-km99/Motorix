using Motorix.BuildingBlocks.Constants;
using Motorix.Infrastructure.Numbering;

namespace Motorix.Tests;

public class DocumentNumberingTests
{
    [Fact]
    public async Task Numbers_AreMonotonic_PerSeries()
    {
        await using var db = TestDb.Create();
        var svc = new DocumentNumberingService(db);

        Assert.Equal(1, await svc.GetNextAsync(1, DocType.Payment));
        Assert.Equal(2, await svc.GetNextAsync(1, DocType.Payment));
        Assert.Equal(3, await svc.GetNextAsync(1, DocType.Payment));
    }

    [Fact]
    public async Task Series_AreIndependent()
    {
        await using var db = TestDb.Create();
        var svc = new DocumentNumberingService(db);

        Assert.Equal(1, await svc.GetNextAsync(1, DocType.Payment));
        Assert.Equal(1, await svc.GetNextAsync(1, DocType.PurchaseInvoice));
        Assert.Equal(1, await svc.GetNextAsync(2, DocType.Payment));
        Assert.Equal(2, await svc.GetNextAsync(1, DocType.Payment));
    }
}
