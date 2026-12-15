namespace Motorix.Modules.Platform.Dtos;

/// <summary>تغيير حالة المعرض (0 تجريبي/1 نشط/2 موقوف/3 مرفوض) + النشاط.</summary>
public sealed record SetShowroomStatusRequest(int Status, bool IsActive);
