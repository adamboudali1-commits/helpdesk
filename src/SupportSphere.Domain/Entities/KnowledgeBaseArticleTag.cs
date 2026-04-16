namespace SupportSphere.Domain.Entities;

public class KnowledgeBaseArticleTag
{
    public Guid ArticleId { get; set; }
    public KnowledgeBaseArticle? Article { get; set; }

    public Guid TagId { get; set; }
    public Tag? Tag { get; set; }
}
