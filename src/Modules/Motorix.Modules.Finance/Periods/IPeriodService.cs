using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Periods;

/// <summary>الفترات المحاسبية (OD-2/OD-3): الترحيل في فترة مفتوحة + لا إقفال مزدوج.</summary>
public interface IPeriodService
{
    Task<AccountingPeriods> ResolveOrCreateOpenAsync(long tenantId, DateTime date, CancellationToken cancellationToken = default);

    Task<AccountingPeriods> CloseAsync(string periodKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AccountingPeriods>> ListAsync(CancellationToken cancellationToken = default);
}
