using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Cashboxes;

/// <summary>عمليات الخزائن (07 §2 + §3.3): كل قاعدة = مستند مرحّل + حركة + لوت عند الحاجة — معاملة ذرية.</summary>
public interface ICashboxService
{
    Task<CashboxDto> CreateAsync(CreateCashboxRequest request, CancellationToken cancellationToken = default);

    Task<CashboxDto> UpdateAsync(long cashboxId, UpdateCashboxRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CashboxDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<DocumentDto> CreateOpeningBalanceAsync(OpeningBalanceRequest request, CancellationToken cancellationToken = default);

    Task<DocumentDto> TransferAsync(TransferRequest request, CancellationToken cancellationToken = default);

    Task<DocumentDto> CreateEntryAsync(long cashboxId, CashEntryRequest request, CancellationToken cancellationToken = default);

    Task<BalanceDto> GetBalanceAsync(long cashboxId, DateTime? asOf, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CashboxEntryDto>> GetEntriesAsync(long cashboxId, DateTime? from, DateTime? to, CancellationToken cancellationToken = default);

    Task<LotsResponse> GetLotsAsync(long cashboxId, CancellationToken cancellationToken = default);

    Task RebuildCacheAsync(long cashboxId, CancellationToken cancellationToken = default);
}
