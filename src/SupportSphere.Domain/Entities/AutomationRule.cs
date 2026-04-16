using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Domain.Entities;

public class AutomationRule : BaseEntity
{
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(800)]
    public string? Description { get; set; }

    public RuleTriggerType Trigger { get; set; }
    public bool IsEnabled { get; set; } = true;

    [MaxLength(4000)]
    public string ConditionJson { get; set; } = "{}";

    [MaxLength(4000)]
    public string ActionJson { get; set; } = "{}";

    public int PriorityOrder { get; set; }
    public DateTime? LastRunAtUtc { get; set; }
    public int ExecutionCount { get; set; }
}
