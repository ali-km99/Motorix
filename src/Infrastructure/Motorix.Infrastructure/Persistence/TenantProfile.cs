using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Infrastructure.Persistence;

/// <summary>يقرأ العملة الوظيفية للمستأجر من قاعدة البيانات (الوحدات لا ترى جداول الهوية).</summary>
public sealed class TenantProfile : ITenantProfile
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;

    public TenantProfile(IAppDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public string FunctionalCurrencyCode
    {
        get
        {
            var tenantId = _tenantContext.RequireTenant();
            return _db.Set<Tenants>().Where(t => t.Id == tenantId).Select(t => t.FunctionalCurrencyCode).FirstOrDefault()
                ?? throw new NotFoundException("tenant not found");
        }
    }
}
