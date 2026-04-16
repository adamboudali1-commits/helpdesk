using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Domain.Entities;

public class Notification : BaseEntity
{
    public Guid RecipientUserId { get; set; }

    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Body { get; set; } = string.Empty;

    [MaxLength(400)]
    public string? Url { get; set; }

    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
