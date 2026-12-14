using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Exchanges;

/// <summary>عمليات الصرافة (07 §3 + docs/10 §2.2): إنشاء+ترقيل ذرية، تخصيصات تتبّع، عكس بشرط SC-32.</summary>
public interface IExchangeDealService
{
    Task<ExchangeDealDto> CreateAsync(CreateExchangeDealRequest request, CancellationToken cancellationToken = default);

    Task<ExchangeDealDto> GetAsync(long documentId, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<ExchangeAllocationDto> AddAllocationAsync(long documentId, AddAllocationRequest request, CancellationToken cancellationToken = default);
}
