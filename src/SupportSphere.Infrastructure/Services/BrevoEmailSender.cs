using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Infrastructure.Options;

namespace SupportSphere.Infrastructure.Services;

public class BrevoEmailSender : IEmailSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly BrevoEmailOptions _options;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(
        IHttpClientFactory httpClientFactory,
        IOptions<BrevoEmailOptions> options,
        ILogger<BrevoEmailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendEmailAsync(string to, string subject, string bodyHtml, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(to))
        {
            _logger.LogWarning("Email recipient is empty. Skipping send.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_options.ApiKey) || string.IsNullOrWhiteSpace(_options.SenderEmail))
        {
            _logger.LogWarning("Brevo email settings are incomplete. Configure BrevoEmail:ApiKey and BrevoEmail:SenderEmail.");
            return;
        }

        var payload = new
        {
            sender = new { name = _options.SenderName, email = _options.SenderEmail },
            to = new[] { new { email = to } },
            subject,
            htmlContent = bodyHtml
        };

        var client = _httpClientFactory.CreateClient();
        var endpoint = $"{_options.BaseUrl.TrimEnd('/')}/v3/smtp/email";

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload)
        };

        request.Headers.Add("api-key", _options.ApiKey);
        request.Headers.Add("accept", "application/json");

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError(
                "Brevo failed to send email to {Recipient}. Status: {StatusCode}. Response: {ResponseBody}",
                to,
                (int)response.StatusCode,
                body);
            return;
        }

        _logger.LogInformation("Email sent via Brevo to {Recipient}. Subject: {Subject}", to, subject);
    }
}
