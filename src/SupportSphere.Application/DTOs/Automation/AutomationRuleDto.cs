using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Automation;

public class AutomationRuleDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public RuleTriggerType Trigger { get; set; }
    public bool IsEnabled { get; set; }
    public string ConditionJson { get; set; } = "{}";
    public string ActionJson { get; set; } = "{}";
    public int PriorityOrder { get; set; }
    public DateTime? LastRunAtUtc { get; set; }
    public int ExecutionCount { get; set; }
}
