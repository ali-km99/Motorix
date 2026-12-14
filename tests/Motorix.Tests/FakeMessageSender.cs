using Motorix.Modules.Identity.Auth;

namespace Motorix.Tests;

/// <summary>مرسال وهمي يسجّل الرسائل.</summary>
public sealed class FakeMessageSender : IMessageSender
{
    public List<(string Target, string Message)> Sent { get; } = new();

    public Task SendAsync(string target, string message, CancellationToken cancellationToken = default)
    {
        Sent.Add((target, message));
        return Task.CompletedTask;
    }
}
