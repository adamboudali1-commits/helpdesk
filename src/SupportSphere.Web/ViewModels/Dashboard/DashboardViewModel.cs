using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Application.DTOs.Notifications;

namespace SupportSphere.Web.ViewModels.Dashboard;

public class DashboardViewModel
{
    public DashboardSummaryDto Summary { get; set; } = new();
    public IReadOnlyList<NotificationDto> UnreadNotifications { get; set; } = Array.Empty<NotificationDto>();
    public DateTime FromUtc { get; set; }
    public DateTime ToUtc { get; set; }
}
