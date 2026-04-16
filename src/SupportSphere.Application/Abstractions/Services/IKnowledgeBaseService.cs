using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.KnowledgeBase;

namespace SupportSphere.Application.Abstractions.Services;

public interface IKnowledgeBaseService
{
    Task<PagedResult<KnowledgeArticleDto>> SearchAsync(string? query, Guid? categoryId, string? tag, string? sort, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<KnowledgeArticleDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<KnowledgeArticleDto> UpsertAsync(UpsertKnowledgeArticleRequest request, Guid authorUserId, CancellationToken cancellationToken = default);
    Task RateArticleAsync(Guid articleId, Guid userId, bool isHelpful, string? reason = null, CancellationToken cancellationToken = default);
}
