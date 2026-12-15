namespace Motorix.Modules.Platform.Dtos;

/// <summary>إسناد خطة لمستأجر (منصة — يبدأ فوراً وينهي الاشتراك السابق النشط).</summary>
public sealed record AssignSubscriptionRequest(long PlanId);
