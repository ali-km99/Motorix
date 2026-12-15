using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Costs;

/// <summary>تقرير تكلفة السيارة (07 §8 — OD-4): التكلفة المحاسبية + النقدية الفعلية + الجسر + «من أين جاء كل مبلغ».</summary>
public interface ICarCostService
{
    Task<CarCostReportDto> GetCostAsync(long carId, CancellationToken cancellationToken = default);
}
