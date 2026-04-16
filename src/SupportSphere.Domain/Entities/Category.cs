using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class Category : BaseEntity
{
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(16)]
    public string ColorHex { get; set; } = "#1f8ef1";

    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    public ICollection<KnowledgeBaseArticle> KnowledgeBaseArticles { get; set; } = new List<KnowledgeBaseArticle>();
}
