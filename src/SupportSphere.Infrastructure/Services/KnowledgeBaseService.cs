using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.KnowledgeBase;
using SupportSphere.Domain.Entities;
using SupportSphere.Infrastructure.Data;
using System.Text.Json;

namespace SupportSphere.Infrastructure.Services;

public class KnowledgeBaseService : IKnowledgeBaseService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly SupportSphereDbContext _context;

    public KnowledgeBaseService(IUnitOfWork unitOfWork, SupportSphereDbContext context)
    {
        _unitOfWork = unitOfWork;
        _context = context;
    }

    public async Task<PagedResult<KnowledgeArticleDto>> SearchAsync(string? query, Guid? categoryId, string? tag, string? sort, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var result = await _unitOfWork.KnowledgeBase.SearchAsync(query, categoryId, tag, sort, page, pageSize, cancellationToken);
        return new PagedResult<KnowledgeArticleDto>
        {
            Items = result.Items.Select(MapArticle).ToList(),
            TotalCount = result.TotalCount,
            Page = result.Page,
            PageSize = result.PageSize
        };
    }

    public async Task<KnowledgeArticleDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        var article = await _unitOfWork.KnowledgeBase.GetBySlugAsync(slug, cancellationToken);
        if (article == null)
        {
            return null;
        }

        article.ViewCount += 1;
        _unitOfWork.KnowledgeBase.Update(article);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapArticle(article);
    }

    public async Task<KnowledgeArticleDto> UpsertAsync(UpsertKnowledgeArticleRequest request, Guid authorUserId, CancellationToken cancellationToken = default)
    {
        var normalizedSlug = NormalizeSlug(string.IsNullOrWhiteSpace(request.Slug) ? request.Title : request.Slug);
        if (string.IsNullOrWhiteSpace(normalizedSlug))
        {
            throw new InvalidOperationException("A valid slug is required.");
        }

        var slugTaken = await _context.KnowledgeBaseArticles
            .AsNoTracking()
            .AnyAsync(x => x.Slug == normalizedSlug && x.Id != request.Id, cancellationToken);

        if (slugTaken)
        {
            throw new InvalidOperationException("Slug already exists. Choose another slug.");
        }

        KnowledgeBaseArticle article;

        if (!request.Id.HasValue || request.Id.Value == Guid.Empty)
        {
            article = new KnowledgeBaseArticle
            {
                Title = request.Title,
                Slug = normalizedSlug,
                Summary = request.Summary,
                ContentMarkdown = request.ContentMarkdown,
                CategoryId = request.CategoryId,
                AuthorUserId = authorUserId,
                IsPublished = request.IsPublished,
                PublishedAtUtc = request.IsPublished ? DateTime.UtcNow : null
            };

            await _unitOfWork.KnowledgeBase.AddAsync(article, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            article.Versions.Add(new KnowledgeBaseArticleVersion
            {
                ArticleId = article.Id,
                VersionNumber = 1,
                ContentMarkdown = article.ContentMarkdown,
                EditedByUserId = authorUserId,
                EditedAtUtc = DateTime.UtcNow,
                ChangeSummary = request.ChangeSummary ?? "Initial version"
            });
        }
        else
        {
            article = await _context.KnowledgeBaseArticles
                .Include(x => x.Versions)
                .Include(x => x.ArticleTags)
                    .ThenInclude(x => x.Tag)
                .FirstOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken)
                ?? throw new KeyNotFoundException("Article not found.");

            article.Title = request.Title;
            article.Slug = normalizedSlug;
            article.Summary = request.Summary;
            article.ContentMarkdown = request.ContentMarkdown;
            article.CategoryId = request.CategoryId;
            article.IsPublished = request.IsPublished;

            if (request.IsPublished && !article.PublishedAtUtc.HasValue)
            {
                article.PublishedAtUtc = DateTime.UtcNow;
            }

            var nextVersion = (article.Versions.Max(x => (int?)x.VersionNumber) ?? 0) + 1;
            article.Versions.Add(new KnowledgeBaseArticleVersion
            {
                ArticleId = article.Id,
                VersionNumber = nextVersion,
                ContentMarkdown = request.ContentMarkdown,
                EditedByUserId = authorUserId,
                EditedAtUtc = DateTime.UtcNow,
                ChangeSummary = request.ChangeSummary ?? "Content update"
            });

            _unitOfWork.KnowledgeBase.Update(article);
        }

        await SyncTagsAsync(article, request.Tags, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return MapArticle(article);
    }

    public async Task RateArticleAsync(Guid articleId, Guid userId, bool isHelpful, string? reason = null, CancellationToken cancellationToken = default)
    {
        var article = await _context.KnowledgeBaseArticles
            .Include(x => x.Ratings)
            .FirstOrDefaultAsync(x => x.Id == articleId, cancellationToken)
            ?? throw new KeyNotFoundException("Article not found.");

        var existing = article.Ratings.FirstOrDefault(x => x.UserId == userId);
        if (existing == null)
        {
            article.Ratings.Add(new KnowledgeBaseArticleRating
            {
                ArticleId = articleId,
                UserId = userId,
                IsHelpful = isHelpful,
                RatedAtUtc = DateTime.UtcNow
            });
        }
        else
        {
            existing.IsHelpful = isHelpful;
            existing.RatedAtUtc = DateTime.UtcNow;
        }

        article.HelpfulCount = article.Ratings.Count(x => x.IsHelpful);
        article.NotHelpfulCount = article.Ratings.Count(x => !x.IsHelpful);

        _context.ActivityLogs.Add(new ActivityLog
        {
            UserId = userId,
            Action = "KnowledgeArticleRated",
            EntityType = nameof(KnowledgeBaseArticle),
            EntityId = articleId,
            MetadataJson = JsonSerializer.Serialize(new
            {
                helpful = isHelpful,
                reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
                helpfulCount = article.HelpfulCount,
                notHelpfulCount = article.NotHelpfulCount
            })
        });

        _unitOfWork.KnowledgeBase.Update(article);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task SyncTagsAsync(KnowledgeBaseArticle article, IReadOnlyList<string> tags, CancellationToken cancellationToken)
    {
        await _context.Entry(article)
            .Collection(x => x.ArticleTags)
            .Query()
            .Include(x => x.Tag)
            .LoadAsync(cancellationToken);

        var normalized = tags
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim().ToLowerInvariant())
            .Distinct()
            .ToHashSet();

        var existingTagIds = article.ArticleTags.Select(x => x.TagId).ToHashSet();
        var toRemove = article.ArticleTags
            .Where(x => x.Tag != null && !normalized.Contains(x.Tag.Name.ToLowerInvariant()))
            .ToList();

        foreach (var item in toRemove)
        {
            article.ArticleTags.Remove(item);
            existingTagIds.Remove(item.TagId);
        }

        var existingTags = await _context.Tags
            .Where(x => normalized.Contains(x.Name))
            .ToListAsync(cancellationToken);

        var existingByName = existingTags.ToDictionary(x => x.Name, x => x);

        foreach (var tagName in normalized)
        {
            if (!existingByName.TryGetValue(tagName, out var tag))
            {
                tag = new Tag { Name = tagName };
                _context.Tags.Add(tag);
                existingByName[tagName] = tag;
            }

            if (existingTagIds.Contains(tag.Id))
            {
                continue;
            }

            article.ArticleTags.Add(new KnowledgeBaseArticleTag
            {
                ArticleId = article.Id,
                TagId = tag.Id,
                Tag = tag
            });
            existingTagIds.Add(tag.Id);
        }
    }

    private static string NormalizeSlug(string value)
    {
        var trimmed = value.Trim().ToLowerInvariant();
        var chars = trimmed
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')
            .ToArray();

        var collapsed = string.Join('-', new string(chars)
            .Split('-', StringSplitOptions.RemoveEmptyEntries));

        return collapsed.Length > 220 ? collapsed[..220] : collapsed;
    }

    private static KnowledgeArticleDto MapArticle(KnowledgeBaseArticle article)
    {
        return new KnowledgeArticleDto
        {
            Id = article.Id,
            Title = article.Title,
            Slug = article.Slug,
            Summary = article.Summary,
            ContentMarkdown = article.ContentMarkdown,
            CategoryId = article.CategoryId,
            CategoryName = article.Category?.Name ?? "General",
            IsPublished = article.IsPublished,
            PublishedAtUtc = article.PublishedAtUtc,
            ViewCount = article.ViewCount,
            HelpfulCount = article.HelpfulCount,
            NotHelpfulCount = article.NotHelpfulCount,
            Tags = article.ArticleTags.Select(x => x.Tag?.Name ?? string.Empty).Where(x => x.Length > 0).ToList()
        };
    }
}
