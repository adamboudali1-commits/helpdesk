using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class KnowledgeBaseArticle : BaseEntity
{
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(220)]
    public string Slug { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Summary { get; set; }

    public string ContentMarkdown { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }

    public Guid AuthorUserId { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public int ViewCount { get; set; }
    public int HelpfulCount { get; set; }
    public int NotHelpfulCount { get; set; }

    public ICollection<KnowledgeBaseArticleVersion> Versions { get; set; } = new List<KnowledgeBaseArticleVersion>();
    public ICollection<KnowledgeBaseArticleRating> Ratings { get; set; } = new List<KnowledgeBaseArticleRating>();
    public ICollection<KnowledgeBaseArticleTag> ArticleTags { get; set; } = new List<KnowledgeBaseArticleTag>();
}
