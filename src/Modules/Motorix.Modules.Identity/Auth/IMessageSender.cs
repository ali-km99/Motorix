namespace Motorix.Modules.Identity.Auth;

/// <summary>إرسال رسائل OTP (بريد/هاتف) — المزود الفعلي في مرحلة النشر.</summary>
public interface IMessageSender
{
    Task SendAsync(string target, string message, CancellationToken cancellationToken = default);
}
