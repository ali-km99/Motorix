using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Periods;

/// <summary>
/// فترات محاسبية: كل مستند يُرحَّل في فترة مفتوحة تُثبت عليه (AccountingPeriodId)؛
/// الإقفال يمنع الترحيل؛ لا إقفال مزدوج للفترة نفسها (BR-P1/P2 — SC-48).
/// </summary>
public sealed class PeriodService : IPeriodService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;

    public PeriodService(IAppDbContext db, IClock clock, ITenantContext tenantContext, ICurrentUser currentUser)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
    }

    public Task<AccountingPeriods> ResolveOrCreateOpenAsync(long tenantId, DateTime date, CancellationToken cancellationToken = default)
    {
        var key = date.ToString("yyyy-MM");
        var period = _db.Set<AccountingPeriods>()
            .FirstOrDefault(p => p.TenantId == tenantId && p.PeriodKey == key);

        if (period is null)
        {
            var start = new DateTime(date.Year, date.Month, 1);
            period = new AccountingPeriods
            {
                TenantId = tenantId,
                PeriodKey = key,
                StartDate = start,
                EndDate = start.AddMonths(1).AddDays(-1),
                Status = (int)AccountingPeriodStatus.Open,
            };
            _db.Add(period);
            return Task.FromResult(period);
        }

        if (period.Status == (int)AccountingPeriodStatus.Closed)
        {
            throw new AppException(ErrorCodes.PeriodClosed, HttpStatus.Conflict, $"period {key} is closed (BR-P1)");
        }

        return Task.FromResult(period);
    }

    public async Task<AccountingPeriods> CloseAsync(string periodKey, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var period = _db.Set<AccountingPeriods>()
            .FirstOrDefault(p => p.TenantId == tenantId && p.PeriodKey == periodKey)
            ?? throw new NotFoundException($"period {periodKey} not found");

        if (period.Status == (int)AccountingPeriodStatus.Closed)
        {
            throw new AppException(ErrorCodes.PeriodClosed, HttpStatus.Conflict, $"period {periodKey} already closed (BR-P2)");
        }

        period.Status = (int)AccountingPeriodStatus.Closed;
        period.ClosedAt = _clock.UtcNow;
        period.ClosedByUserId = _currentUser.UserId;
        await _db.SaveChangesAsync(cancellationToken);
        return period;
    }

    public Task<IReadOnlyList<AccountingPeriods>> ListAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var periods = _db.Set<AccountingPeriods>()
            .Where(p => p.TenantId == tenantId)
            .OrderBy(p => p.PeriodKey)
            .ToList();
        return Task.FromResult<IReadOnlyList<AccountingPeriods>>(periods);
    }
}
