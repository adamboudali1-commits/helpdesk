using System.ComponentModel.DataAnnotations;

namespace SupportSphere.Application.DTOs.Tickets;

public class AddTicketTagRequest
{
    [Required]
    [MaxLength(60)]
    public string TagName { get; set; } = string.Empty;
}
