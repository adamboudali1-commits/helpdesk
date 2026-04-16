using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.KnowledgeBase;
using SupportSphere.Web.ViewModels.Tickets;

namespace SupportSphere.Web.ViewModels.KnowledgeBase;

public class KnowledgeBaseIndexViewModel
{
    public PagedResult<KnowledgeArticleDto> Articles { get; set; } = new();
    public IReadOnlyList<CategoryOption> Categories { get; set; } = Array.Empty<CategoryOption>();
    public IReadOnlyList<string> AvailableTags { get; set; } = Array.Empty<string>();
    public IReadOnlyList<KnowledgeArticleDto> FeaturedArticles { get; set; } = Array.Empty<KnowledgeArticleDto>();
    public string? Query { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Tag { get; set; }
    public string Sort { get; set; } = "relevance";

    public int TotalPages => Articles.PageSize <= 0
        ? 1
        : (int)Math.Ceiling(Articles.TotalCount / (double)Articles.PageSize);
}
