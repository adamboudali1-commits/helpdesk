using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.Abstractions.Services;

public interface ISlaPolicyService
{
    Task<SlaPolicySettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default);

    Task<SlaPolicySettingsDto> SaveSettingsAsync(
        SlaPolicySettingsDto settings,
        Guid actorUserId,
        string actorDisplayName,
        CancellationToken cancellationToken = default);

    TimeSpan GetFirstResponseTarget(SlaPolicySettingsDto settings, TicketPriority priority, TicketSource source);
    TimeSpan GetResolutionTarget(SlaPolicySettingsDto settings, TicketPriority priority, TicketSource source);
    TimeSpan GetRiskLeadTime(SlaPolicySettingsDto settings, TicketPriority priority, TicketSource source);
}
