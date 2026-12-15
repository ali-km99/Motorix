namespace Motorix.Modules.Finance.Dtos;

/// <summary>طلب تصنيف مصروف تشغيلي (docs/10 §2.5).</summary>
public sealed record CreateExpenseCategoryRequest(
    string Name);
