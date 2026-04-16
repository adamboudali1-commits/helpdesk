using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class TicketHistory : BaseEntity
{
    public Guid TicketId { get; set; }
    public Ticket? Ticket { get; set; }

    [MaxLength(80)]
    public string EventType { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string? OldValue { get; set; }

    [MaxLength(4000)]
    public string? NewValue { get; set; }

    public Guid PerformedByUserId { get; set; }

    [MaxLength(160)]
    public string PerformedByDisplayName { get; set; } = string.Empty;

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
