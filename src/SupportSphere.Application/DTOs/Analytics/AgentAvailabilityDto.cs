namespace SupportSphere.Application.DTOs.Analytics;

public class AgentAvailabilityDto
{
    public Guid AgentId { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public int ActiveTickets { get; set; }
    public decimal UtilizationRate { get; set; }
    public bool IsAvailable { get; set; }
    public decimal PerformanceRating { get; set; }
    public int PerformanceFeedbackCount { get; set; }
    public string AvailabilityStatus { get; set; } = "Disponible";
}
