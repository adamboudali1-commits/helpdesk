using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class KnowledgeBaseArticleRating : BaseEntity
{
    public Guid ArticleId { get; set; }
    public KnowledgeBaseArticle? Article { get; set; }
    public Guid UserId { get; set; }
    public bool IsHelpful { get; set; }
    public DateTime RatedAtUtc { get; set; } = DateTime.UtcNow;
}
