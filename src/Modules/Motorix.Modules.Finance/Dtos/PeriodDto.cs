using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Dtos;

/// <summary>فترة محاسبية.</summary>
public sealed record PeriodDto(
    long Id,
    string PeriodKey,
    DateTime StartDate,
    DateTime EndDate,
    int Status,
    DateTime? ClosedAt)
{
    public static PeriodDto From(AccountingPeriods period) =>
        new(period.Id, period.PeriodKey, period.StartDate, period.EndDate, period.Status, period.ClosedAt);
}
