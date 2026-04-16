using System.ComponentModel.DataAnnotations;

namespace SupportSphere.Application.DTOs.KnowledgeBase;

public class UpsertKnowledgeArticleRequest
{
    public Guid? Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(220)]
    public string Slug { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Summary { get; set; }

    [Required]
    public string ContentMarkdown { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }
    public bool IsPublished { get; set; }
    public IReadOnlyList<string> Tags { get; set; } = Array.Empty<string>();
    public string? ChangeSummary { get; set; }
}
