using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Domain.Entities;

public class Ticket : BaseEntity
{
    [MaxLength(32)]
    public string TicketNumber { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(8000)]
    public string Description { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }

    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public TicketSource Source { get; set; } = TicketSource.ContactForm;

    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDateUtc { get; set; }
    public DateTime? FirstResponseAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? SlaDeadlineUtc { get; set; }

    public bool IsArchived { get; set; }
    public bool IsSpam { get; set; }
    public bool IsDeleted { get; set; }

    public Guid? AssignedAgentId { get; set; }
    public Guid CustomerId { get; set; }

    [MaxLength(120)]
    public string? ExternalChannelReference { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    public ICollection<TicketHistory> History { get; set; } = new List<TicketHistory>();
    public ICollection<TicketTag> TicketTags { get; set; } = new List<TicketTag>();
}
