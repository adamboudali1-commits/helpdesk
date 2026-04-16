namespace SupportSphere.Application.DTOs.Tickets;

public class TicketHistoryEntryDto
{
    public string EventType { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string PerformedBy { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
}
