using Microsoft.Extensions.Logging;

namespace Motorix.Modules.Identity.Auth;

/// <summary>مرسال التطوير: يسجّل الرسالة في السجل بدل الإرسال الفعلي.</summary>
public sealed class ConsoleMessageSender : IMessageSender
{
    private readonly ILogger<ConsoleMessageSender> _logger;

    public ConsoleMessageSender(ILogger<ConsoleMessageSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string target, string message, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Message to {Target}: {Message}", target, message);
        return Task.CompletedTask;
    }
}
