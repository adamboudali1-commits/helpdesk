namespace SupportSphere.Application.DTOs.Analytics;

public class DashboardSummaryDto
{
    public int OpenTickets { get; set; }
    public int PendingTickets { get; set; }
    public int ResolvedTickets { get; set; }
    public int ClosedTickets { get; set; }
    public int SlaBreaches { get; set; }
    public int TicketsAtRiskNextTwoHours { get; set; }
    public int EscalationAlertsCount { get; set; }

    public int ActiveAgents { get; set; }
    public int AvailableAgents { get; set; }
    public int BusyAgents { get; set; }

    public decimal AverageResponseMinutes { get; set; }
    public decimal MeanTimeToResolutionMinutes { get; set; }
    public decimal FirstContactResolutionRate { get; set; }

    public decimal FirstResponseSlaRate { get; set; }
    public decimal ResolutionSlaRate { get; set; }
    public decimal SlaComplianceRate { get; set; }

    public decimal ResolutionRate { get; set; }
    public decimal CsatScore { get; set; }
    public decimal CsatPositiveRate { get; set; }
    public int CsatResponses { get; set; }

    public IReadOnlyList<AnalyticsPointDto> TicketsPerDay { get; set; } = Array.Empty<AnalyticsPointDto>();
    public IReadOnlyList<AnalyticsPointDto> CategoriesDistribution { get; set; } = Array.Empty<AnalyticsPointDto>();
    public IReadOnlyList<AnalyticsPointDto> SlaComplianceBySource { get; set; } = Array.Empty<AnalyticsPointDto>();
    public IReadOnlyList<AnalyticsPointDto> SlaBreachesByPriority { get; set; } = Array.Empty<AnalyticsPointDto>();
    public IReadOnlyList<AnalyticsPointDto> AgentWorkload { get; set; } = Array.Empty<AnalyticsPointDto>();
    public IReadOnlyList<AgentPerformanceDto> AgentPerformance { get; set; } = Array.Empty<AgentPerformanceDto>();
    public IReadOnlyList<AgentAvailabilityDto> AgentAvailability { get; set; } = Array.Empty<AgentAvailabilityDto>();
    public IReadOnlyList<SlaEscalationAlertDto> EscalationAlerts { get; set; } = Array.Empty<SlaEscalationAlertDto>();
}
