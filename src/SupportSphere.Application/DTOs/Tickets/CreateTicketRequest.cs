using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Tickets;

public class CreateTicketRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(8000)]
    public string Description { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }
    
    [MaxLength(200)]
    public string? NewCategoryName { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketSource Source { get; set; } = TicketSource.ContactForm;
    public string? ExternalChannelReference { get; set; }
    public IReadOnlyList<string> InitialTags { get; set; } = Array.Empty<string>();
}
