using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Analytics;

public class SlaEscalationAlertDto
{
    public Guid TicketId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public DateTime? SlaDeadlineUtc { get; set; }
    public int MinutesToDeadline { get; set; }
    public bool IsBreached { get; set; }
    public string AssignedAgentName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
}
