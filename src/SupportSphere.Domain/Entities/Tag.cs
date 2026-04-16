using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class Tag : BaseEntity
{
    [MaxLength(60)]
    public string Name { get; set; } = string.Empty;

    public bool IsSystemTag { get; set; }

    public ICollection<TicketTag> TicketTags { get; set; } = new List<TicketTag>();
    public ICollection<KnowledgeBaseArticleTag> KnowledgeBaseArticleTags { get; set; } = new List<KnowledgeBaseArticleTag>();
}
