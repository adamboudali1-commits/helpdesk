using SupportSphere.Application.DTOs.Analytics;

namespace SupportSphere.Application.Abstractions.Services;

public interface IAnalyticsService
{
    Task<DashboardSummaryDto> GetDashboardSummaryAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);
    Task<KpiDrilldownDto> GetKpiDrilldownAsync(string metricId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);
}
