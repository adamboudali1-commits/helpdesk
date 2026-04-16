using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Tickets;

public class TicketDto
{
    public Guid Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public DateTime CreatedDateUtc { get; set; }
    public DateTime? UpdatedDateUtc { get; set; }
    public DateTime? SlaDeadlineUtc { get; set; }
    public string RequesterName { get; set; } = string.Empty;
    public string RequesterEmail { get; set; } = string.Empty;
    public Guid? AssignedAgentId { get; set; }
    public string? AssignedAgentName { get; set; }
    public Guid CustomerId { get; set; }
    public bool IsArchived { get; set; }
    public bool IsSpam { get; set; }
    public bool IsDeleted { get; set; }
    public IReadOnlyList<string> Tags { get; set; } = Array.Empty<string>();
    public IReadOnlyList<TicketAttachmentDto> Attachments { get; set; } = Array.Empty<TicketAttachmentDto>();
    public IReadOnlyList<TicketCommentDto> Comments { get; set; } = Array.Empty<TicketCommentDto>();
    public IReadOnlyList<TicketHistoryEntryDto> History { get; set; } = Array.Empty<TicketHistoryEntryDto>();
}
