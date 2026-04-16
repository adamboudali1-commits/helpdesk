using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Tickets;

public class UpdateTicketPriorityRequest
{
    public TicketPriority Priority { get; set; }
}
