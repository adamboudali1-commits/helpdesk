using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Analytics;

public class SlaPolicySettingsDto
{
    public List<SlaPriorityPolicyDto> PriorityPolicies { get; set; } = new();
    public List<SlaChannelPolicyDto> ChannelPolicies { get; set; } = new();

    public int CriticalUnassignedEscalationMinutes { get; set; } = 15;
    public int EscalationCooldownMinutes { get; set; } = 60;

    public bool EnableInAppEscalation { get; set; } = true;
    public bool EnableEmailEscalation { get; set; } = true;
    public bool EnableWebhookEscalation { get; set; } = true;

    public DateTime? UpdatedAtUtc { get; set; }
    public string UpdatedByDisplayName { get; set; } = string.Empty;
}

public class SlaPriorityPolicyDto
{
    public TicketPriority Priority { get; set; }
    public int FirstResponseMinutes { get; set; }
    public int ResolutionMinutes { get; set; }
    public int RiskLeadMinutes { get; set; }
}

public class SlaChannelPolicyDto
{
    public TicketSource Source { get; set; }
    public int FirstResponseBufferMinutes { get; set; }
    public int ResolutionBufferMinutes { get; set; }
    public int RiskLeadBufferMinutes { get; set; }
}
