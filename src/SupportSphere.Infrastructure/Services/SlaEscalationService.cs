using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class SlaEscalationService : ISlaEscalationService
{
    private const string EscalationActionPrefix = "SlaEscalationSent";

    private readonly SupportSphereDbContext _context;
    private readonly ISlaPolicyService _slaPolicyService;
    private readonly IEmailSender _emailSender;
    private readonly IWebhookDispatcher _webhookDispatcher;
    private readonly ILogger<SlaEscalationService> _logger;

    public SlaEscalationService(
        SupportSphereDbContext context,
        ISlaPolicyService slaPolicyService,
        IEmailSender emailSender,
        IWebhookDispatcher webhookDispatcher,
        ILogger<SlaEscalationService> logger)
    {
        _context = context;
        _slaPolicyService = slaPolicyService;
        _emailSender = emailSender;
        _webhookDispatcher = webhookDispatcher;
        _logger = logger;
    }

    public async Task<SlaEscalationRunResultDto> RunEscalationPassAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _slaPolicyService.GetSettingsAsync(cancellationToken);
        var now = DateTime.UtcNow;

        var tickets = await _context.Tickets
            .AsNoTracking()
            .Where(x => !x.IsArchived && !x.IsSpam && !x.IsDeleted
                && (x.Status == TicketStatus.Open || x.Status == TicketStatus.Pending || x.Status == TicketStatus.OnHold))
            .ToListAsync(cancellationToken);

        if (tickets.Count == 0)
        {
            return new SlaEscalationRunResultDto();
        }

        var candidates = new List<EscalationCandidate>();

        foreach (var ticket in tickets)
        {
            if (ticket.Priority == TicketPriority.Critical
                && !ticket.AssignedAgentId.HasValue
                && ticket.CreatedDateUtc <= now.AddMinutes(-settings.CriticalUnassignedEscalationMinutes))
            {
                candidates.Add(new EscalationCandidate(ticket, "critical-unassigned", "Critical ticket has been unassigned beyond threshold."));
            }

            if (!ticket.SlaDeadlineUtc.HasValue)
            {
                continue;
            }

            var riskLead = _slaPolicyService.GetRiskLeadTime(settings, ticket.Priority, ticket.Source);

            if (ticket.SlaDeadlineUtc.Value < now)
            {
                candidates.Add(new EscalationCandidate(ticket, "deadline-breached", "Ticket SLA deadline is breached."));
            }
            else if (ticket.SlaDeadlineUtc.Value <= now.Add(riskLead))
            {
                candidates.Add(new EscalationCandidate(ticket, "deadline-risk", "Ticket is at risk of SLA breach.", riskLead));
            }
        }

        if (candidates.Count == 0)
        {
            return new SlaEscalationRunResultDto();
        }

        var cutoff = now.AddMinutes(-settings.EscalationCooldownMinutes);
        var candidateTicketIds = candidates.Select(x => x.Ticket.Id).Distinct().ToList();

        var recentEscalations = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action.StartsWith(EscalationActionPrefix)
                && x.EntityType == nameof(Ticket)
                && x.EntityId.HasValue
                && candidateTicketIds.Contains(x.EntityId.Value)
                && x.CreatedAtUtc >= cutoff)
            .Select(x => new { x.Action, x.EntityId })
            .ToListAsync(cancellationToken);

        var recentSet = recentEscalations
            .Where(x => x.EntityId.HasValue)
            .Select(x => $"{x.EntityId}:{x.Action}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var Admins = await (
                from user in _context.Users.AsNoTracking()
                join userRole in _context.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
                join role in _context.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                where user.IsActive && !user.IsDeleted && role.NormalizedName == "Agent helpdesk"
            select new EscalationRecipient(user.Id, user.Email, user.DisplayName))
            .ToListAsync(cancellationToken);

        var result = new SlaEscalationRunResultDto
        {
            ConsideredCount = candidates.Count
        };

        foreach (var candidate in candidates)
        {
            var actionName = $"{EscalationActionPrefix}.{candidate.Reason}";
            var dedupKey = $"{candidate.Ticket.Id}:{actionName}";

            if (recentSet.Contains(dedupKey))
            {
                result.SkippedDueToCooldownCount += 1;
                continue;
            }

            try
            {
                await EscalateAsync(candidate, settings, Admins, actionName, cancellationToken);
                result.EscalatedCount += 1;
                recentSet.Add(dedupKey);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to escalate ticket {TicketNumber} for reason {Reason}", candidate.Ticket.TicketNumber, candidate.Reason);
            }
        }

        if (result.EscalatedCount > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return result;
    }

    private async Task EscalateAsync(
        EscalationCandidate candidate,
        SlaPolicySettingsDto settings,
        IReadOnlyList<EscalationRecipient> Admins,
        string actionName,
        CancellationToken cancellationToken)
    {
        var ticket = candidate.Ticket;
        var now = DateTime.UtcNow;
        var subject = $"[SupportSphere][SLA] Escalation {ticket.TicketNumber}";
        var message = $"{candidate.Message} Ticket: {ticket.TicketNumber} - {ticket.Title}. Priority: {ticket.Priority}. Status: {ticket.Status}.";
        var link = $"/Tickets/Details/{ticket.Id}";

        if (settings.EnableInAppEscalation)
        {
            foreach (var admin in Admins)
            {
                var notification = new Notification
                {
                    RecipientUserId = admin.Id,
                    Title = $"SLA escalation {ticket.TicketNumber}",
                    Body = message,
                    Url = link,
                    Channel = NotificationChannel.InApp,
                    IsRead = false,
                    CreatedAtUtc = now
                };

                await _context.Notifications.AddAsync(notification, cancellationToken);
            }

            if (ticket.AssignedAgentId.HasValue)
            {
                var notification = new Notification
                {
                    RecipientUserId = ticket.AssignedAgentId.Value,
                    Title = $"SLA escalation {ticket.TicketNumber}",
                    Body = message,
                    Url = link,
                    Channel = NotificationChannel.InApp,
                    IsRead = false,
                    CreatedAtUtc = now
                };

                await _context.Notifications.AddAsync(notification, cancellationToken);
            }
        }

        if (settings.EnableEmailEscalation)
        {
            var recipients = Admins
                .Select(x => x.Email)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var recipient in recipients)
            {
                await _emailSender.SendEmailAsync(
                    recipient!,
                    subject,
                    $"<p>{message}</p><p><a href=\"{link}\">Open ticket</a></p>",
                    cancellationToken);
            }
        }

        if (settings.EnableWebhookEscalation)
        {
            await _webhookDispatcher.DispatchAsync("ticket.escalated", new
            {
                ticket.Id,
                ticket.TicketNumber,
                ticket.Title,
                ticket.Priority,
                ticket.Status,
                ticket.Source,
                reason = candidate.Reason,
                message = candidate.Message,
                candidate.Ticket.SlaDeadlineUtc,
                candidate.RiskLead
            }, cancellationToken);
        }

        await _context.ActivityLogs.AddAsync(new ActivityLog
        {
            Action = actionName,
            EntityType = nameof(Ticket),
            EntityId = ticket.Id,
            MetadataJson = JsonSerializer.Serialize(new
            {
                ticket.TicketNumber,
                ticket.Priority,
                ticket.Status,
                reason = candidate.Reason,
                message = candidate.Message,
                ticket.SlaDeadlineUtc,
                candidate.RiskLead,
                occurredAtUtc = now
            }),
            CreatedAtUtc = now,
            UserDisplayName = "SLA Escalation Service"
        }, cancellationToken);
    }

    private sealed record EscalationCandidate(
        Ticket Ticket,
        string Reason,
        string Message,
        TimeSpan? RiskLead = null);

    private sealed record EscalationRecipient(Guid Id, string? Email, string DisplayName);
}
