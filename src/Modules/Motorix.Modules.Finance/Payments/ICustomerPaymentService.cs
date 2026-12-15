using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Payments;

/// <summary>تحصيلات العملاء (direction=in — 07 §4.2/§12 — OD-5): قبض بقيمة MWA ± فرق محقق؛
/// الإسناد للبيع أو للقسط لا يتجاوز المستحق.</summary>
public interface ICustomerPaymentService
{
    Task<CollectionDto> CollectAsync(CreateCollectionRequest request, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<CollectionDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
