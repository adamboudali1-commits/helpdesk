using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class TicketComment : BaseEntity
{
    public Guid TicketId { get; set; }
    public Ticket? Ticket { get; set; }

    public Guid AuthorUserId { get; set; }

    [MaxLength(160)]
    public string AuthorDisplayName { get; set; } = string.Empty;

    [MaxLength(8000)]
    public string Body { get; set; } = string.Empty;

    public bool IsInternal { get; set; }
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
}
