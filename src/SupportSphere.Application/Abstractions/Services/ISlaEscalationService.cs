using SupportSphere.Application.DTOs.Analytics;

namespace SupportSphere.Application.Abstractions.Services;

public interface ISlaEscalationService
{
    Task<SlaEscalationRunResultDto> RunEscalationPassAsync(CancellationToken cancellationToken = default);
}
