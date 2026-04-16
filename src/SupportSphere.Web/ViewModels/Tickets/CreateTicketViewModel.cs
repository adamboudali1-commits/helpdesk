using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Web.ViewModels.Tickets;

public class CreateTicketViewModel
{
    public static readonly IReadOnlyList<string> DefaultSuggestedTags =
    [
        "request-support",
        "bug",
        "feature-request",
        "feedback",
        "urgent"
    ];

    [Display(Name = "Title")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [MaxLength(200, ErrorMessage = "The field {0} must be a string or array type with a maximum length of '{1}'.")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Description")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [MaxLength(8000, ErrorMessage = "The field {0} must be a string or array type with a maximum length of '{1}'.")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Category")]
    public Guid? CategoryId { get; set; }

    [Display(Name = "New Category")]
    [MaxLength(200, ErrorMessage = "The field {0} must be a string or array type with a maximum length of '{1}'.")]
    public string? NewCategoryName { get; set; }

    [Display(Name = "Priority")]
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;

    [Display(Name = "Tags")]
    public string? TagsCsv { get; set; }

    public IReadOnlyList<string> SuggestedTags { get; set; } = DefaultSuggestedTags;
    public IReadOnlyList<string> SelectedTags { get; set; } = Array.Empty<string>();

    [Display(Name = "Attachment")]
    public IFormFile? Attachment { get; set; }
    public IReadOnlyList<CategoryOption> Categories { get; set; } = Array.Empty<CategoryOption>();
}
