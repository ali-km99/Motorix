using Motorix.BuildingBlocks.Abstractions;
using Motorix.Infrastructure.Persistence;
using Motorix.Modules.Treasury.Entities;

namespace Motorix.Infrastructure.Reference;

/// <summary>يتحقق من وجود العملة في Currencies (المستوى العالمي).</summary>
public sealed class CurrencyValidator : ICurrencyValidator
{
    private readonly MotorixDbContext _db;

    public CurrencyValidator(MotorixDbContext db)
    {
        _db = db;
    }

    public bool IsSupported(string currencyCode) =>
        _db.Set<Currencies>().Any(c => c.Code == currencyCode && c.IsActive);
}
