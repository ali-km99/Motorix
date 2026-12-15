namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>إنشاء تقييم (1–5 نجوم + تعليق اختياري) — مستخدم مسجّل، تقييم واحد لكل معرض.</summary>
public sealed record CreateReviewRequest(int Rating, string? Comment);
