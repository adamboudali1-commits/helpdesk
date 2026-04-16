using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Services;

namespace SupportSphere.Infrastructure.Services;

public class SlaEscalationBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SlaEscalationBackgroundService> _logger;

    public SlaEscalationBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<SlaEscalationBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var escalationService = scope.ServiceProvider.GetRequiredService<ISlaEscalationService>();
                var result = await escalationService.RunEscalationPassAsync(stoppingToken);

                if (result.EscalatedCount > 0)
                {
                    _logger.LogInformation(
                        "SLA escalation pass completed. Escalated={Escalated} SkippedCooldown={Skipped} Considered={Considered}",
                        result.EscalatedCount,
                        result.SkippedDueToCooldownCount,
                        result.ConsideredCount);
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "SLA escalation background pass failed.");
            }

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
