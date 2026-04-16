namespace SupportSphere.Application.DTOs.Analytics;

public class KpiDrilldownDto
{
    public string MetricId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public IReadOnlyList<KpiDrilldownRowDto> Rows { get; set; } = Array.Empty<KpiDrilldownRowDto>();
}

public class KpiDrilldownRowDto
{
    public string Dimension { get; set; } = string.Empty;
    public string Segment { get; set; } = string.Empty;
    public decimal MetricValue { get; set; }
    public int TicketCount { get; set; }
    public decimal SharePercent { get; set; }
    public string Insight { get; set; } = string.Empty;
}
