namespace SupportSphere.Application.DTOs.Analytics;

public class AgentPerformanceDto
{
    public Guid AgentId { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public int AssignedTickets { get; set; }
    public int ResolvedTickets { get; set; }
    public decimal AverageResponseMinutes { get; set; }
    public decimal ResolutionRate { get; set; }
}
