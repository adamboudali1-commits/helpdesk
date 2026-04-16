using System.ComponentModel.DataAnnotations;
using SupportSphere.Web.ViewModels.Tickets;

namespace SupportSphere.Web.ViewModels.KnowledgeBase;

public class KnowledgeBaseEditorViewModel
{
    public Guid? Id { get; set; }

    [Display(Name = "Title")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [MaxLength(200, ErrorMessage = "The field {0} must be a string or array type with a maximum length of '{1}'.")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Slug")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [MaxLength(220, ErrorMessage = "The field {0} must be a string or array type with a maximum length of '{1}'.")]
    public string Slug { get; set; } = string.Empty;

    [Display(Name = "Summary")]
    [MaxLength(1000, ErrorMessage = "The field {0} must be a string or array type with a maximum length of '{1}'.")]
    public string? Summary { get; set; }

    [Display(Name = "Markdown Content")]
    [Required(ErrorMessage = "The {0} field is required.")]
    public string ContentMarkdown { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public Guid CategoryId { get; set; }

    [Display(Name = "Published")]
    public bool IsPublished { get; set; }

    [Display(Name = "Tags")]
    public string? TagsCsv { get; set; }

    [Display(Name = "Change Summary")]
    public string? ChangeSummary { get; set; }
    public IReadOnlyList<CategoryOption> Categories { get; set; } = Array.Empty<CategoryOption>();
}
