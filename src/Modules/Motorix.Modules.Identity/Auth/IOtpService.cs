namespace Motorix.Modules.Identity.Auth;

public interface IOtpService
{
    Task RequestAsync(string target, int type, CancellationToken cancellationToken = default);

    Task<bool> VerifyAsync(string target, int type, string code, CancellationToken cancellationToken = default);
}
