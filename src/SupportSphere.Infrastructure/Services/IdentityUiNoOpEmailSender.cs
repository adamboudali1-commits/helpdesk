using Microsoft.Extensions.Logging;

namespace SupportSphere.Infrastructure.Services;

public class IdentityUiNoOpEmailSender : Microsoft.AspNetCore.Identity.UI.Services.IEmailSender
{
    private readonly ILogger<IdentityUiNoOpEmailSender> _logger;

    public IdentityUiNoOpEmailSender(ILogger<IdentityUiNoOpEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        _logger.LogInformation("Identity email requested for {Email}. Subject: {Subject}", email, subject);
        return Task.CompletedTask;
    }
}
