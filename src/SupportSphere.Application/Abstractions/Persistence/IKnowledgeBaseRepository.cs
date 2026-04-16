using SupportSphere.Application.Common;
using SupportSphere.Domain.Entities;

namespace SupportSphere.Application.Abstractions.Persistence;

public interface IKnowledgeBaseRepository : IRepository<KnowledgeBaseArticle>
{
    Task<PagedResult<KnowledgeBaseArticle>> SearchAsync(string? query, Guid? categoryId, string? tag, string? sort, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<KnowledgeBaseArticle?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
}
