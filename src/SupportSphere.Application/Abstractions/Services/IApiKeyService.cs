using SupportSphere.Application.DTOs.ApiKeys;

namespace SupportSphere.Application.Abstractions.Services;

public interface IApiKeyService
{
    Task<(ApiKeyDto ApiKey, string PlainTextKey)> CreateAsync(CreateApiKeyRequest request, Guid createdByUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApiKeyDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task RevokeAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ValidateAsync(string providedApiKey, CancellationToken cancellationToken = default);
}
