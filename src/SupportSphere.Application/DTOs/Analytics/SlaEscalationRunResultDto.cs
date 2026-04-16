namespace SupportSphere.Application.DTOs.Analytics;

public class SlaEscalationRunResultDto
{
    public int EscalatedCount { get; set; }
    public int SkippedDueToCooldownCount { get; set; }
    public int ConsideredCount { get; set; }
}
