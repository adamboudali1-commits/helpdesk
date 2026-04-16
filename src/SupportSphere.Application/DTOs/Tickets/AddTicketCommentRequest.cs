using System.ComponentModel.DataAnnotations;

namespace SupportSphere.Application.DTOs.Tickets;

public class AddTicketCommentRequest
{
    [Required]
    [MaxLength(8000)]
    public string Body { get; set; } = string.Empty;

    public bool IsInternal { get; set; }
}
