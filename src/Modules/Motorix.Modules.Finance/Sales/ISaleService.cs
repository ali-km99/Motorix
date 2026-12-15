using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Sales;

/// <summary>المبيعات (07 §8 — SC-21/46): snapshot COGS وGrossProfit عند الترحيل لا يتحركان؛
/// تحصيل وأقساط عبر محرك الدفع (OD-5).</summary>
public interface ISaleService
{
    Task<SaleDto> CreateAsync(CreateSaleRequest request, CancellationToken cancellationToken = default);

    Task<SaleDto> PostAsync(long documentId, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<SaleDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
