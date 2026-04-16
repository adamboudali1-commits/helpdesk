using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class WebhookSubscription : BaseEntity
{
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(400)]
    public string TargetUrl { get; set; } = string.Empty;

    [MaxLength(200)]
    public string EventName { get; set; } = string.Empty;

    [MaxLength(180)]
    public string Secret { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime? LastDeliveryAtUtc { get; set; }
}
