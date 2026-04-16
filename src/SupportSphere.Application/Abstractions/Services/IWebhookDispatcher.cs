namespace SupportSphere.Application.Abstractions.Services;

public interface IWebhookDispatcher
{
    Task DispatchAsync(string eventName, object payload, CancellationToken cancellationToken = default);
}
