using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Purchases;

/// <summary>فواتير الشراء (07 §4) — ترحيلها يولّد مكوّنات PurchaseBase + التزام المورد.</summary>
public interface IPurchaseInvoiceService
{
    Task<PurchaseInvoiceDto> CreateDraftAsync(CreatePurchaseInvoiceRequest request, CancellationToken cancellationToken = default);

    Task<PurchaseInvoiceDto> PostAsync(long documentId, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<PurchaseInvoiceDto> ReplaceAsync(long documentId, ReplacePurchaseInvoiceRequest request, CancellationToken cancellationToken = default);

    Task<PurchaseInvoiceDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
