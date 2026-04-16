using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class KnowledgeBaseArticleVersion : BaseEntity
{
    public Guid ArticleId { get; set; }
    public KnowledgeBaseArticle? Article { get; set; }

    public int VersionNumber { get; set; }
    public string ContentMarkdown { get; set; } = string.Empty;
    public Guid EditedByUserId { get; set; }
    public DateTime EditedAtUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    public string? ChangeSummary { get; set; }
}
