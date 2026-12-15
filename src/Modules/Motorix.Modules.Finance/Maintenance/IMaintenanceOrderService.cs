using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Maintenance;

/// <summary>
/// أوامر الصيانة ورسملتها (07 §7 — SC-19/20): Treatment Capitalize يولّد مكوّن
/// CapitalizedMaintenance ويُرحَّل Dr مخزون / Cr مركز؛ Expense = Dr مصروف صيانة بلا مكوّن.
/// بعد البيع الرسملة ممنوعة (400) — والدفعة لا تُنشئ تكلفة إطلاقاً.
/// </summary>
public interface IMaintenanceOrderService
{
    Task<MaintenanceOrderDto> CreateAsync(CreateMaintenanceOrderRequest request, CancellationToken cancellationToken = default);

    Task<MaintenanceOrderDto> PostAsync(long documentId, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<MaintenanceOrderDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
