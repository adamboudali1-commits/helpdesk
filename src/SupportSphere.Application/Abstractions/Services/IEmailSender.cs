namespace SupportSphere.Application.Abstractions.Services;

public interface IEmailSender
{
    Task SendEmailAsync(string to, string subject, string bodyHtml, CancellationToken cancellationToken = default);
}
