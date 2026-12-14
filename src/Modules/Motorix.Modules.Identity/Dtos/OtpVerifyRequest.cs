namespace Motorix.Modules.Identity.Dtos;

public sealed record OtpVerifyRequest(string Target, int Type, string Code);
