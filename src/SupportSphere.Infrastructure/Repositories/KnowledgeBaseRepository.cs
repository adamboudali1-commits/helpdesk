using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Common;
using SupportSphere.Domain.Entities;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Repositories;

public class KnowledgeBaseRepository : GenericRepository<KnowledgeBaseArticle>, IKnowledgeBaseRepository
{
    public KnowledgeBaseRepository(SupportSphereDbContext context)
        : base(context)
    {
    }

    public async Task<PagedResult<KnowledgeBaseArticle>> SearchAsync(string? query, Guid? categoryId, string? tag, string? sort, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 12 : pageSize;

        IQueryable<KnowledgeBaseArticle> dataQuery = Context.KnowledgeBaseArticles
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.ArticleTags)
                .ThenInclude(x => x.Tag)
            .Where(x => x.IsPublished);

        var normalizedSort = string.IsNullOrWhiteSpace(sort) ? "relevance" : sort.Trim().ToLowerInvariant();
        var normalizedTag = string.IsNullOrWhiteSpace(tag) ? null : tag.Trim().ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(normalizedTag))
        {
            dataQuery = dataQuery.Where(x => x.ArticleTags.Any(t => t.Tag != null && t.Tag.Name == normalizedTag));
        }

        var normalizedQuery = string.IsNullOrWhiteSpace(query) ? null : query.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(normalizedQuery))
        {
            var terms = normalizedQuery
                .Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.Ordinal)
                .Take(6)
                .ToArray();

            foreach (var term in terms)
            {
                var captured = term;
                dataQuery = dataQuery.Where(x =>
                    x.Title.ToLower().Contains(captured)
                    || (x.Summary != null && x.Summary.ToLower().Contains(captured))
                    || x.ContentMarkdown.ToLower().Contains(captured)
                    || x.ArticleTags.Any(t => t.Tag != null && t.Tag.Name.Contains(captured)));
            }
        }

        if (categoryId.HasValue)
        {
            dataQuery = dataQuery.Where(x => x.CategoryId == categoryId.Value);
        }

        if (normalizedSort == "helpful")
        {
            dataQuery = dataQuery
                .OrderByDescending(x => x.HelpfulCount)
                .ThenByDescending(x => x.ViewCount)
                .ThenByDescending(x => x.PublishedAtUtc ?? x.CreatedAtUtc);
        }
        else if (normalizedSort == "popular")
        {
            dataQuery = dataQuery
                .OrderByDescending(x => x.ViewCount)
                .ThenByDescending(x => x.HelpfulCount)
                .ThenByDescending(x => x.PublishedAtUtc ?? x.CreatedAtUtc);
        }
        else if (normalizedSort == "newest" || string.IsNullOrWhiteSpace(normalizedQuery))
        {
            dataQuery = dataQuery
                .OrderByDescending(x => x.PublishedAtUtc ?? x.CreatedAtUtc)
                .ThenByDescending(x => x.HelpfulCount);
        }
        else
        {
            dataQuery = dataQuery
                .OrderByDescending(x => x.Title.ToLower() == normalizedQuery)
                .ThenByDescending(x => x.Title.ToLower().StartsWith(normalizedQuery))
                .ThenByDescending(x => x.Title.ToLower().Contains(normalizedQuery))
                .ThenByDescending(x => x.Summary != null && x.Summary.ToLower().Contains(normalizedQuery))
                .ThenByDescending(x => x.ContentMarkdown.ToLower().Contains(normalizedQuery))
                .ThenByDescending(x => x.HelpfulCount)
                .ThenByDescending(x => x.ViewCount)
                .ThenByDescending(x => x.PublishedAtUtc ?? x.CreatedAtUtc);
        }

        var total = await dataQuery.CountAsync(cancellationToken);
        var items = await dataQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<KnowledgeBaseArticle>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<KnowledgeBaseArticle?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        return await Context.KnowledgeBaseArticles
            .Include(x => x.Category)
            .Include(x => x.Versions)
            .Include(x => x.ArticleTags)
                .ThenInclude(x => x.Tag)
            .FirstOrDefaultAsync(x => x.Slug == slug, cancellationToken);
    }
}
