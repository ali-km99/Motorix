namespace Motorix.Modules.Identity.Dtos;

/// <summary>طلب رمز تحقق — Type: 0 بريد، 1 هاتف.</summary>
public sealed record OtpRequest(string Target, int Type);
