using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class WebhookDispatcher : IWebhookDispatcher
{
    private readonly SupportSphereDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookDispatcher> _logger;

    public WebhookDispatcher(
        SupportSphereDbContext context,
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookDispatcher> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task DispatchAsync(string eventName, object payload, CancellationToken cancellationToken = default)
    {
        var subscriptions = await _context.WebhookSubscriptions
            .Where(x => x.IsActive && x.EventName == eventName)
            .ToListAsync(cancellationToken);

        if (subscriptions.Count == 0)
        {
            return;
        }

        var client = _httpClientFactory.CreateClient();
        var payloadJson = JsonSerializer.Serialize(new
        {
            eventName,
            occurredAtUtc = DateTime.UtcNow,
            data = payload
        });

        foreach (var subscription in subscriptions)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, subscription.TargetUrl)
                {
                    Content = JsonContent.Create(new
                    {
                        eventName,
                        payload,
                        occurredAtUtc = DateTime.UtcNow
                    })
                };

                if (!string.IsNullOrWhiteSpace(subscription.Secret))
                {
                    var signature = CreateSignature(payloadJson, subscription.Secret);
                    request.Headers.Add("X-SupportSphere-Signature", signature);
                }

                var response = await client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    subscription.LastDeliveryAtUtc = DateTime.UtcNow;
                }
                else
                {
                    _logger.LogWarning("Webhook delivery failed for {WebhookName} with status {StatusCode}", subscription.Name, response.StatusCode);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Webhook delivery exception for {WebhookName}", subscription.Name);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static string CreateSignature(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
