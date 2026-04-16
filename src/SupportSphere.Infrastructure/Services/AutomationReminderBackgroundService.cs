using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class AutomationReminderBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AutomationReminderBackgroundService> _logger;

    public AutomationReminderBackgroundService(IServiceProvider serviceProvider, ILogger<AutomationReminderBackgroundService> logger)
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
                var context = scope.ServiceProvider.GetRequiredService<SupportSphereDbContext>();
                var automationService = scope.ServiceProvider.GetRequiredService<IAutomationService>();
                var threshold = DateTime.UtcNow.AddHours(-48);

                var staleTickets = await context.Tickets
                    .Where(x => (x.Status == TicketStatus.Open || x.Status == TicketStatus.Pending)
                        && (x.UpdatedDateUtc ?? x.CreatedDateUtc) < threshold)
                    .OrderBy(x => x.UpdatedDateUtc ?? x.CreatedDateUtc)
                    .Take(100)
                    .ToListAsync(stoppingToken);

                foreach (var ticket in staleTickets)
                {
                    await automationService.EvaluateRulesAsync(ticket, RuleTriggerType.Scheduled, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Automation reminder background task failed.");
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }
}
