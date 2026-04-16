using SupportSphere.Application.DTOs.Analytics;

namespace SupportSphere.Web.ViewModels.Reports;

public class ReportsPageViewModel
{
    public DashboardSummaryDto Summary { get; set; } = new();
    public DateTime FromUtc { get; set; }
    public DateTime ToUtc { get; set; }
}
