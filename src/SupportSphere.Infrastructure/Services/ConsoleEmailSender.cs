using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Services;

namespace SupportSphere.Infrastructure.Services;

public class ConsoleEmailSender : IEmailSender
{
    private readonly ILogger<ConsoleEmailSender> _logger;

    public ConsoleEmailSender(ILogger<ConsoleEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(string to, string subject, string bodyHtml, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Email queued to {To}. Subject: {Subject}", to, subject);
        return Task.CompletedTask;
    }
}
