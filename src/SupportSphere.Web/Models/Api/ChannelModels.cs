using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Web.Models.Api;

public class EmailIngestionRequest
{
    [Required]
    [EmailAddress]
    public string SenderEmail { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    [MaxLength(8000)]
    public string Body { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
}

public class LiveChatIngestionRequest
{
    [Required]
    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Message { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
}
