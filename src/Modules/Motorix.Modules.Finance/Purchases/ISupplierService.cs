using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Purchases;

/// <summary>موردو 07 §4.1 — بيانات مرجعية + رصيد مشتق (التزامات − إسندات).</summary>
public interface ISupplierService
{
    Task<SupplierDto> CreateAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default);

    Task<SupplierDto> UpdateAsync(long supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupplierDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<SupplierDto> GetAsync(long supplierId, CancellationToken cancellationToken = default);

    Task<SupplierBalanceDto> GetBalanceAsync(long supplierId, CancellationToken cancellationToken = default);

    /// <summary>رصيد عميل مشتق (الالتزامات − التحصيلات) — يكتمل مضمونه مع المبيعات (المرحلة 9).</summary>
    Task<CustomerBalanceDto> GetCustomerBalanceAsync(long customerId, CancellationToken cancellationToken = default);
}
