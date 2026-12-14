namespace Motorix.Modules.Finance.Dtos;

/// <summary>
/// عمولة الصراف (OD-1): مصروف افتراضياً (0) أو مُرأَّس استثناءً (1) بشروط — طريقة الدفع 0 ضمن المدفوع/1 منفصلة/2 محسومة من المستلم.
/// </summary>
public sealed record CommissionSpec(
    decimal Amount,
    string? CurrencyCode,
    int PaymentMethod,
    int Treatment,
    string? Justification);
