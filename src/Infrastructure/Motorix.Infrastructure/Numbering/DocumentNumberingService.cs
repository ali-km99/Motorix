using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.Infrastructure.Persistence;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Infrastructure.Numbering;

/// <summary>
/// الترقيم الموحّد: (TenantId, DocType) → NextNumber.
/// يُستدعى ضمن معاملة الترحيل (المرحلة 2 تضيف الحماية على مستوى SQL).
/// </summary>
public sealed class DocumentNumberingService : IDocumentNumbering
{
    private readonly MotorixDbContext _db;

    public DocumentNumberingService(MotorixDbContext db)
    {
        _db = db;
    }

    public Task<long> GetNextAsync(long tenantId, DocType docType, CancellationToken cancellationToken = default) =>
        GetNextRawAsync(tenantId, (int)docType, cancellationToken);

    public async Task<long> GetNextRawAsync(long tenantId, int seriesKey, CancellationToken cancellationToken = default)
    {
        var set = _db.Set<DocumentCounters>();
        var key = seriesKey;
        var counter = await set.FindAsync(new object[] { tenantId, key }, cancellationToken);
        if (counter is null)
        {
            var first = new DocumentCounters { TenantId = tenantId, DocType = key, NextNumber = 2 };
            set.Add(first);
            await _db.SaveChangesAsync(cancellationToken);
            return 1;
        }

        var issued = counter.NextNumber;
        counter.NextNumber = issued + 1;
        await _db.SaveChangesAsync(cancellationToken);
        return issued;
    }
}
