using Motorix.Modules.Finance.Dtos;

namespace Motorix.Modules.Finance.Maintenance;

/// <summary>المصروفات التشغيلية (docs/10 §2.5) — تصنيف + مبلغ/عملة، لا تدخل LandedCost إطلاقاً.</summary>
public interface IExpenseService
{
    Task<ExpenseCategoryDto> CreateCategoryAsync(CreateExpenseCategoryRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExpenseCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default);

    Task<ExpenseDto> CreateAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default);

    Task<ExpenseDto> PostAsync(long documentId, CancellationToken cancellationToken = default);

    Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default);

    Task<ExpenseDto> GetAsync(long documentId, CancellationToken cancellationToken = default);
}
