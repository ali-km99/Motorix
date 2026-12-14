namespace Motorix.Modules.Finance.Dtos;

/// <summary>تعديل الخزينة: الاسم/التفعيل فقط — العملة لا تتغير أبداً.</summary>
public sealed record UpdateCashboxRequest(
    string? Name,
    bool? IsActive);
