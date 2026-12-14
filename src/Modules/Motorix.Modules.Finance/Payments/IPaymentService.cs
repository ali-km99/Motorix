using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Payments;

/// <summary>دفعات الموردين (07 §4.1/§12) — تسديد بقيمة محمَّلة + خروج نقدي بقيمة MWA ± فرق عملة محقق.</summary>
public interface IPaymentService
{
    Task<PaymentDto> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<PaymentDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
