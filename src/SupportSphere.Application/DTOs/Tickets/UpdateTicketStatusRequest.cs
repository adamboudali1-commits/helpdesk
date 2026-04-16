using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Tickets;

public class UpdateTicketStatusRequest
{
    public TicketStatus Status { get; set; }
    public string? Reason { get; set; }
}
