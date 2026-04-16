using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.ApiKeys;
using SupportSphere.Domain.Entities;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Helpers;

namespace SupportSphere.Infrastructure.Services;

public class ApiKeyService : IApiKeyService
{
    private readonly SupportSphereDbContext _context;

    public ApiKeyService(SupportSphereDbContext context)
    {
        _context = context;
    }

    public async Task<(ApiKeyDto ApiKey, string PlainTextKey)> CreateAsync(CreateApiKeyRequest request, Guid createdByUserId, CancellationToken cancellationToken = default)
    {
        var rawKey = $"ss_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var hashed = SecurityHashHelper.Sha256(rawKey);

        var entity = new ApiKey
        {
            Name = request.Name,
            HashedKey = hashed,
            ScopesCsv = request.ScopesCsv,
            ExpiresAtUtc = request.ExpiresAtUtc,
            IsRevoked = false,
            CreatedByUserId = createdByUserId,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _context.ApiKeys.AddAsync(entity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return (ToDto(entity), rawKey);
    }

    public async Task<IReadOnlyList<ApiKeyDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ApiKeys
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => ToDto(x))
            .ToListAsync(cancellationToken);
    }

    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var key = await _context.ApiKeys.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (key == null)
        {
            return;
        }

        key.IsRevoked = true;
        key.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ValidateAsync(string providedApiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providedApiKey))
        {
            return false;
        }

        var hashed = SecurityHashHelper.Sha256(providedApiKey);
        var now = DateTime.UtcNow;

        var key = await _context.ApiKeys
            .FirstOrDefaultAsync(
                x => x.HashedKey == hashed
                    && !x.IsRevoked
                    && (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc.Value > now),
                cancellationToken);

        if (key == null)
        {
            return false;
        }

        key.LastUsedAtUtc = now;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static ApiKeyDto ToDto(ApiKey entity)
    {
        return new ApiKeyDto
        {
            Id = entity.Id,
            Name = entity.Name,
            ScopesCsv = entity.ScopesCsv,
            ExpiresAtUtc = entity.ExpiresAtUtc,
            IsRevoked = entity.IsRevoked,
            LastUsedAtUtc = entity.LastUsedAtUtc,
            CreatedAtUtc = entity.CreatedAtUtc
        };
    }
}
