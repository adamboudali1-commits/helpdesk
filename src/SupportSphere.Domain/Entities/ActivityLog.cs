using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class ActivityLog : BaseEntity
{
    public Guid? UserId { get; set; }

    [MaxLength(160)]
    public string? UserDisplayName { get; set; }

    [MaxLength(120)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(120)]
    public string EntityType { get; set; } = string.Empty;

    public Guid? EntityId { get; set; }

    [MaxLength(4000)]
    public string? MetadataJson { get; set; }

    [MaxLength(80)]
    public string? IpAddress { get; set; }
}
