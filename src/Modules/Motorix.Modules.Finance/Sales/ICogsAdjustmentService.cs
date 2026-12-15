using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Sales;

/// <summary>تعديل تكلفة ما بعد البيع (07 §8.4 — OD-3/SC-21/45): ستة شروط إلزامية بوابة تحقق؛
/// Dr COGS / Cr مورد أو نقد — لا يمر بالمخزون ولا يلمس snapshot التاريخي.</summary>
public interface ICogsAdjustmentService
{
    Task<CogsAdjustmentDto> CreateAsync(CreateCogsAdjustmentRequest request, CancellationToken cancellationToken = default);

    Task<CogsAdjustmentDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
