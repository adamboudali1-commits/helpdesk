using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class AnalyticsService : IAnalyticsService
{
    private const string CsatActionName = "TicketCsatSubmitted";
    private const int AgentCapacityBaseline = 8;

    private readonly SupportSphereDbContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISlaPolicyService _slaPolicyService;
    private readonly ICurrentUserContext _currentUser;

    public AnalyticsService(SupportSphereDbContext context, IUnitOfWork unitOfWork, ISlaPolicyService slaPolicyService, ICurrentUserContext currentUser)
    {
        _context = context;
        _unitOfWork = unitOfWork;
        _slaPolicyService = slaPolicyService;
        _currentUser = currentUser;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        var settings = await _slaPolicyService.GetSettingsAsync(cancellationToken);

        var query = _context.Tickets
            .AsNoTracking()
            .Include(x => x.Comments)
            .AsQueryable();

        if (_currentUser.IsInRole("Utilisateur"))
        {
            query = query.Where(x => x.CustomerId == _currentUser.UserId);
        }
        else if (_currentUser.IsInRole("Agent technique"))
        {
            query = query.Where(x => x.AssignedAgentId == _currentUser.UserId);
        }

        var tickets = await query.ToListAsync(cancellationToken);

        var categoryLookup = await _context.Categories
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

        var userDisplayNames = await _context.Users
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);

        var activeTickets = tickets
            .Where(IsActiveTicket)
            .ToList();

        var periodTickets = tickets
            .Where(x => !x.IsDeleted
                && !x.IsSpam
                && x.CreatedDateUtc >= fromUtc
                && x.CreatedDateUtc <= toUtc)
            .ToList();

        var visibleTickets = tickets
            .Where(x => !x.IsDeleted && !x.IsSpam)
            .ToList();

        var resolvedTicketsInWindow = tickets
            .Where(x => IsResolvedStatus(x.Status)
                && x.ResolvedAtUtc.HasValue
                && x.ResolvedAtUtc.Value >= fromUtc
                && x.ResolvedAtUtc.Value <= toUtc)
            .ToList();

        var totalTickets = periodTickets.Count;
        var openTickets = activeTickets.Count(x => x.Status == TicketStatus.Open);
        var pendingTickets = activeTickets.Count(x => x.Status == TicketStatus.Pending);
        var resolvedTickets = tickets.Count(x => !x.IsDeleted && !x.IsSpam && x.Status == TicketStatus.Solved);
        var closedTickets = tickets.Count(x => !x.IsDeleted && !x.IsSpam && x.Status == TicketStatus.Closed);

        var now = DateTime.UtcNow;
        var slaBreaches = activeTickets.Count(x =>
            x.SlaDeadlineUtc.HasValue
            && x.SlaDeadlineUtc.Value < now);

        var ticketsAtRisk = activeTickets.Count(x =>
            x.SlaDeadlineUtc.HasValue
            && x.SlaDeadlineUtc.Value >= now
            && x.SlaDeadlineUtc.Value <= now.Add(_slaPolicyService.GetRiskLeadTime(settings, x.Priority, x.Source)));

        var responseValues = periodTickets
            .Where(x => x.FirstResponseAtUtc.HasValue && x.FirstResponseAtUtc.Value >= x.CreatedDateUtc)
            .Select(x => (x.FirstResponseAtUtc!.Value - x.CreatedDateUtc).TotalMinutes)
            .ToList();

        var averageResponseMinutes = responseValues.Count == 0
            ? 0m
            : Convert.ToDecimal(Math.Round(responseValues.Average(), 2));

        var mttrValues = resolvedTicketsInWindow
            .Where(x => x.ResolvedAtUtc.HasValue && x.ResolvedAtUtc.Value >= x.CreatedDateUtc)
            .Select(x => (x.ResolvedAtUtc!.Value - x.CreatedDateUtc).TotalMinutes)
            .ToList();

        var meanTimeToResolutionMinutes = mttrValues.Count == 0
            ? 0m
            : Convert.ToDecimal(Math.Round(mttrValues.Average(), 2));

        var firstResponseEligible = periodTickets.Count;
        var firstResponseSlaCompliant = periodTickets.Count(x =>
            x.FirstResponseAtUtc.HasValue
            && x.FirstResponseAtUtc.Value <= x.CreatedDateUtc.Add(_slaPolicyService.GetFirstResponseTarget(settings, x.Priority, x.Source)));

        var firstResponseSlaRate = SafePercent(firstResponseSlaCompliant, firstResponseEligible);

        var resolutionEligible = resolvedTicketsInWindow.Count;
        var resolutionSlaCompliant = resolvedTicketsInWindow.Count(x =>
        {
            var resolutionDeadline = x.SlaDeadlineUtc ?? x.CreatedDateUtc.Add(_slaPolicyService.GetResolutionTarget(settings, x.Priority, x.Source));
            return x.ResolvedAtUtc.HasValue && x.ResolvedAtUtc.Value <= resolutionDeadline;
        });

        var resolutionSlaRate = SafePercent(resolutionSlaCompliant, resolutionEligible);
        var slaComplianceRate = Math.Round((firstResponseSlaRate * 0.4m) + (resolutionSlaRate * 0.6m), 2);

        var fcrEligible = resolvedTicketsInWindow.Count;
        var fcrResolved = resolvedTicketsInWindow.Count(x =>
            x.Comments.Count(comment => !comment.IsInternal && comment.AuthorUserId != x.CustomerId) <= 1);
        var firstContactResolutionRate = SafePercent(fcrResolved, fcrEligible);

        var resolutionRate = totalTickets == 0
            ? 0m
            : Math.Round(((resolvedTickets + closedTickets) / (decimal)totalTickets) * 100m, 2);

        var csatLogs = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action == CsatActionName
                && x.EntityType == "Ticket"
                && x.CreatedAtUtc >= fromUtc
                && x.CreatedAtUtc <= toUtc)
            .Select(x => x.MetadataJson)
            .ToListAsync(cancellationToken);

        var csatScores = new List<int>();
        foreach (var metadataJson in csatLogs)
        {
            if (TryExtractCsatScore(metadataJson, out var score))
            {
                csatScores.Add(score);
            }
        }

        var csatResponses = csatScores.Count;
        var csatScore = csatResponses == 0
            ? 0m
            : Convert.ToDecimal(Math.Round(csatScores.Average(), 2));

        var csatPositiveRate = csatResponses == 0
            ? 0m
            : Math.Round((csatScores.Count(x => x >= 4) / (decimal)csatResponses) * 100m, 2);

        var start = fromUtc.Date;
        var end = toUtc.Date;
        var trendSource = periodTickets;

        if (trendSource.Count == 0 && visibleTickets.Count > 0)
        {
            end = visibleTickets.Max(x => x.CreatedDateUtc).Date;
            start = end.AddDays(-13);
            trendSource = visibleTickets
                .Where(x => x.CreatedDateUtc.Date >= start && x.CreatedDateUtc.Date <= end)
                .ToList();
        }

        var ticketsByDate = trendSource
            .Where(x => x.CreatedDateUtc >= start && x.CreatedDateUtc < end.AddDays(1))
            .GroupBy(x => x.CreatedDateUtc.Date)
            .ToDictionary(x => x.Key, x => x.Count());

        var ticketsPerDay = new List<AnalyticsPointDto>();
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            ticketsByDate.TryGetValue(day, out var count);
            ticketsPerDay.Add(new AnalyticsPointDto
            {
                Label = day.ToString("MM-dd"),
                Value = count
            });
        }

        var categorySource = periodTickets.Count > 0 ? periodTickets : visibleTickets;

        var categoryStats = categorySource
            .GroupBy(x => categoryLookup.TryGetValue(x.CategoryId, out var name) ? name : "Uncategorized")
            .Select(x => new AnalyticsPointDto
            {
                Label = x.Key,
                Value = x.Count()
            })
            .OrderByDescending(x => x.Value)
            .Take(6)
            .ToList();

        if (categoryStats.Count == 0)
        {
            categoryStats = categoryLookup
                .Values
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .Take(6)
                .Select(x => new AnalyticsPointDto
                {
                    Label = x,
                    Value = 0
                })
                .ToList();
        }

        var performance = periodTickets
            .Where(x => x.AssignedAgentId.HasValue)
            .GroupBy(x => x.AssignedAgentId!.Value)
            .Select(group =>
            {
                var assigned = group.Count();
                var resolved = group.Count(t => t.Status == TicketStatus.Solved || t.Status == TicketStatus.Closed);
                var responseTimes = group
                    .Where(t => t.FirstResponseAtUtc.HasValue)
                    .Select(t => (t.FirstResponseAtUtc!.Value - t.CreatedDateUtc).TotalMinutes)
                    .ToList();

                var averageResponse = responseTimes.Count == 0 ? 0m : Convert.ToDecimal(Math.Round(responseTimes.Average(), 2));

                return new AgentPerformanceDto
                {
                    AgentId = group.Key,
                    AgentName = userDisplayNames.TryGetValue(group.Key, out var displayName) ? displayName : "Agent technique",
                    AssignedTickets = assigned,
                    ResolvedTickets = resolved,
                    AverageResponseMinutes = averageResponse,
                    ResolutionRate = assigned == 0 ? 0m : Math.Round((resolved / (decimal)assigned) * 100m, 2)
                };
            })
            .OrderByDescending(x => x.ResolvedTickets)
            .Take(6)
            .ToList();

        var activeAgents = await (
                from user in _context.Users.AsNoTracking()
                join userRole in _context.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
                join role in _context.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                where user.IsActive
                    && !user.IsDeleted
                    && (role.NormalizedName == "Agent technique" || role.NormalizedName == "Agent helpdesk")
                select new { user.Id, user.DisplayName, user.AvailabilityStatus })
            .Distinct()
            .ToListAsync(cancellationToken);

        var activeTicketByAgent = activeTickets
            .Where(x => x.AssignedAgentId.HasValue)
            .GroupBy(x => x.AssignedAgentId!.Value)
            .ToDictionary(x => x.Key, x => x.Count());

        var assignedAgentByTicket = visibleTickets
            .Where(x => x.AssignedAgentId.HasValue)
            .ToDictionary(x => x.Id, x => x.AssignedAgentId!.Value);

        var csatFeedbackLogs = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action == CsatActionName
                && x.EntityType == nameof(Ticket)
                && x.EntityId.HasValue
                && x.CreatedAtUtc >= fromUtc
                && x.CreatedAtUtc <= toUtc)
            .Select(x => new
            {
                TicketId = x.EntityId!.Value,
                x.MetadataJson
            })
            .ToListAsync(cancellationToken);

        var performanceScoresByAgent = new Dictionary<Guid, List<int>>();
        foreach (var feedback in csatFeedbackLogs)
        {
            if (!assignedAgentByTicket.TryGetValue(feedback.TicketId, out var agentId))
            {
                continue;
            }

            if (!TryExtractCsatScore(feedback.MetadataJson, out var score))
            {
                continue;
            }

            if (!performanceScoresByAgent.TryGetValue(agentId, out var scores))
            {
                scores = new List<int>();
                performanceScoresByAgent[agentId] = scores;
            }

            scores.Add(score);
        }

        var agentAvailability = activeAgents
            .Select(agent =>
            {
                activeTicketByAgent.TryGetValue(agent.Id, out var activeCount);
                var utilization = Math.Round(Math.Min(100m, (activeCount / (decimal)AgentCapacityBaseline) * 100m), 2);

                performanceScoresByAgent.TryGetValue(agent.Id, out var feedbackScores);
                var feedbackCount = feedbackScores?.Count ?? 0;
                var performanceRating = feedbackCount == 0
                    ? 0m
                    : Convert.ToDecimal(Math.Round(feedbackScores!.Average(), 2));

                return new AgentAvailabilityDto
                {
                    AgentId = agent.Id,
                    AgentName = string.IsNullOrWhiteSpace(agent.DisplayName) ? "Agent technique" : agent.DisplayName,
                    ActiveTickets = activeCount,
                    UtilizationRate = utilization,
                    IsAvailable = activeCount < AgentCapacityBaseline,
                    PerformanceRating = performanceRating,
                    PerformanceFeedbackCount = feedbackCount,
                    AvailabilityStatus = agent.AvailabilityStatus ?? "Disponible"
                };
            })
            .OrderBy(x => x.ActiveTickets)
            .ToList();

        var activeAgentsCount = agentAvailability.Count;
        var availableAgents = agentAvailability.Count(x => x.IsAvailable);
        var busyAgents = activeAgentsCount - availableAgents;

        var agentWorkload = agentAvailability
            .OrderByDescending(x => x.ActiveTickets)
            .Take(8)
            .Select(x => new AnalyticsPointDto
            {
                Label = x.AgentName,
                Value = x.ActiveTickets
            })
            .ToList();

        var escalationAlerts = activeTickets
            .Where(x => IsEscalationCandidate(x, now, settings))
            .Select(x =>
            {
                var deadline = x.SlaDeadlineUtc;
                var minutesToDeadline = deadline.HasValue
                    ? (int)Math.Round((deadline.Value - now).TotalMinutes)
                    : int.MaxValue;

                return new SlaEscalationAlertDto
                {
                    TicketId = x.Id,
                    TicketNumber = x.TicketNumber,
                    Title = x.Title,
                    Priority = x.Priority,
                    Status = x.Status,
                    SlaDeadlineUtc = deadline,
                    MinutesToDeadline = minutesToDeadline,
                    IsBreached = deadline.HasValue && deadline.Value < now,
                    AssignedAgentName = x.AssignedAgentId.HasValue && userDisplayNames.TryGetValue(x.AssignedAgentId.Value, out var displayName)
                        ? displayName
                        : "Unassigned",
                    CustomerName = userDisplayNames.TryGetValue(x.CustomerId, out var customerName)
                        ? customerName
                        : "Client inconnu"
                };
            })
            .OrderByDescending(x => x.IsBreached)
            .ThenBy(x => x.MinutesToDeadline)
            .ThenByDescending(x => x.Priority)
            .Take(8)
            .ToList();

        var breachesByPriority = Enum.GetValues<TicketPriority>()
            .OrderByDescending(x => x)
            .Select(priority => new AnalyticsPointDto
            {
                Label = priority.ToString(),
                Value = activeTickets.Count(x =>
                    x.Priority == priority
                    && x.SlaDeadlineUtc.HasValue
                    && x.SlaDeadlineUtc.Value < now)
            })
            .ToList();

        var slaSourceScope = periodTickets.Count > 0 ? periodTickets : visibleTickets;

        var slaComplianceBySource = Enum.GetValues<TicketSource>()
            .Select(source =>
            {
                var group = slaSourceScope
                    .Where(x => x.Source == source)
                    .ToList();

                var groupFirstEligible = group.Count;
                var groupFirstCompliant = group.Count(x =>
                    x.FirstResponseAtUtc.HasValue
                    && x.FirstResponseAtUtc.Value <= x.CreatedDateUtc.Add(_slaPolicyService.GetFirstResponseTarget(settings, x.Priority, x.Source)));

                var groupResolved = group
                    .Where(x => IsResolvedStatus(x.Status) && x.ResolvedAtUtc.HasValue)
                    .ToList();

                var groupResolutionCompliant = groupResolved.Count(x =>
                {
                    var deadline = x.SlaDeadlineUtc ?? x.CreatedDateUtc.Add(_slaPolicyService.GetResolutionTarget(settings, x.Priority, x.Source));
                    return x.ResolvedAtUtc!.Value <= deadline;
                });

                var groupFirstRate = SafePercent(groupFirstCompliant, groupFirstEligible);
                var groupResolutionRate = SafePercent(groupResolutionCompliant, groupResolved.Count);
                var groupSlaRate = Math.Round((groupFirstRate * 0.4m) + (groupResolutionRate * 0.6m), 2);

                return new AnalyticsPointDto
                {
                    Label = source.ToString(),
                    Value = groupSlaRate
                };
            })
            .OrderByDescending(x => x.Value)
            .ToList();

        return new DashboardSummaryDto
        {
            OpenTickets = openTickets,
            PendingTickets = pendingTickets,
            ResolvedTickets = resolvedTickets,
            ClosedTickets = closedTickets,
            SlaBreaches = slaBreaches,
            TicketsAtRiskNextTwoHours = ticketsAtRisk,
            EscalationAlertsCount = escalationAlerts.Count,
            ActiveAgents = activeAgentsCount,
            AvailableAgents = availableAgents,
            BusyAgents = busyAgents,
            AverageResponseMinutes = averageResponseMinutes,
            MeanTimeToResolutionMinutes = meanTimeToResolutionMinutes,
            FirstContactResolutionRate = firstContactResolutionRate,
            FirstResponseSlaRate = firstResponseSlaRate,
            ResolutionSlaRate = resolutionSlaRate,
            SlaComplianceRate = slaComplianceRate,
            ResolutionRate = resolutionRate,
            CsatScore = csatScore,
            CsatPositiveRate = csatPositiveRate,
            CsatResponses = csatResponses,
            TicketsPerDay = ticketsPerDay,
            CategoriesDistribution = categoryStats,
            SlaComplianceBySource = slaComplianceBySource,
            SlaBreachesByPriority = breachesByPriority,
            AgentWorkload = agentWorkload,
            AgentPerformance = performance,
            AgentAvailability = agentAvailability,
            EscalationAlerts = escalationAlerts
        };
    }

    public async Task<KpiDrilldownDto> GetKpiDrilldownAsync(string metricId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        var normalizedMetric = (metricId ?? string.Empty).Trim().ToLowerInvariant();
        var settings = await _slaPolicyService.GetSettingsAsync(cancellationToken);

        var query = _context.Tickets
            .AsNoTracking()
            .Include(x => x.Comments)
            .AsQueryable();

        if (_currentUser.IsInRole("Utilisateur"))
        {
            query = query.Where(x => x.CustomerId == _currentUser.UserId);
        }
        else if (_currentUser.IsInRole("Agent technique"))
        {
            query = query.Where(x => x.AssignedAgentId == _currentUser.UserId);
        }

        var tickets = await query.ToListAsync(cancellationToken);

        var categories = await _context.Categories
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

        var users = await _context.Users
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);

        var scopedTickets = tickets
            .Where(x => !x.IsArchived
                && !x.IsDeleted
                && !x.IsSpam
                && x.CreatedDateUtc >= fromUtc
                && x.CreatedDateUtc <= toUtc)
            .ToList();

        return normalizedMetric switch
        {
            "sla-compliance" => BuildSlaComplianceDrilldown(scopedTickets, categories, settings),
            "mttr" => BuildMttrDrilldown(scopedTickets, categories),
            "fcr" => BuildFcrDrilldown(scopedTickets, categories),
            "csat" => await BuildCsatDrilldownAsync(scopedTickets, cancellationToken),
            "workload" => BuildWorkloadDrilldown(scopedTickets, users),
            _ => new KpiDrilldownDto
            {
                MetricId = normalizedMetric,
                Title = "Drilldown",
                Summary = "No drilldown available for this metric.",
                GeneratedAtUtc = DateTime.UtcNow,
                Rows = Array.Empty<KpiDrilldownRowDto>()
            }
        };
    }

    private KpiDrilldownDto BuildSlaComplianceDrilldown(
        IReadOnlyList<Ticket> tickets,
        IReadOnlyDictionary<Guid, string> categories,
        SlaPolicySettingsDto settings)
    {
        var total = tickets.Count;

        var rows = tickets
            .GroupBy(x => categories.TryGetValue(x.CategoryId, out var name) ? name : "Uncategorized")
            .Select(group =>
            {
                var firstEligible = group.Count();
                var firstCompliant = group.Count(x =>
                    x.FirstResponseAtUtc.HasValue
                    && x.FirstResponseAtUtc.Value <= x.CreatedDateUtc.Add(_slaPolicyService.GetFirstResponseTarget(settings, x.Priority, x.Source)));

                var resolvedGroup = group
                    .Where(x => IsResolvedStatus(x.Status) && x.ResolvedAtUtc.HasValue)
                    .ToList();

                var resolutionCompliant = resolvedGroup.Count(x =>
                {
                    var deadline = x.SlaDeadlineUtc ?? x.CreatedDateUtc.Add(_slaPolicyService.GetResolutionTarget(settings, x.Priority, x.Source));
                    return x.ResolvedAtUtc!.Value <= deadline;
                });

                var firstRate = SafePercent(firstCompliant, firstEligible);
                var resolutionRate = SafePercent(resolutionCompliant, resolvedGroup.Count);
                var weighted = Math.Round((firstRate * 0.4m) + (resolutionRate * 0.6m), 2);

                return new KpiDrilldownRowDto
                {
                    Dimension = "Category",
                    Segment = group.Key,
                    MetricValue = weighted,
                    TicketCount = group.Count(),
                    SharePercent = SafePercent(group.Count(), total),
                    Insight = $"First response SLA: {firstRate:F2}%, resolution SLA: {resolutionRate:F2}%"
                };
            })
            .OrderByDescending(x => x.MetricValue)
            .Take(12)
            .ToList();

        var overall = rows.Count == 0 ? 0m : Math.Round(rows.Average(x => x.MetricValue), 2);

        return new KpiDrilldownDto
        {
            MetricId = "sla-compliance",
            Title = "SLA Compliance Root Causes",
            Summary = $"Average segmented compliance: {overall:F2}%",
            GeneratedAtUtc = DateTime.UtcNow,
            Rows = rows
        };
    }

    private static KpiDrilldownDto BuildMttrDrilldown(
        IReadOnlyList<Ticket> tickets,
        IReadOnlyDictionary<Guid, string> categories)
    {
        var resolved = tickets
            .Where(x => IsResolvedStatus(x.Status)
                && x.ResolvedAtUtc.HasValue
                && x.ResolvedAtUtc.Value >= x.CreatedDateUtc)
            .ToList();

        var total = resolved.Count;

        var rows = resolved
            .GroupBy(x => categories.TryGetValue(x.CategoryId, out var name) ? name : "Uncategorized")
            .Select(group =>
            {
                var mttr = Convert.ToDecimal(Math.Round(group.Average(x => (x.ResolvedAtUtc!.Value - x.CreatedDateUtc).TotalMinutes), 2));
                var count = group.Count();

                return new KpiDrilldownRowDto
                {
                    Dimension = "Category",
                    Segment = group.Key,
                    MetricValue = mttr,
                    TicketCount = count,
                    SharePercent = SafePercent(count, total),
                    Insight = "Lower values indicate faster resolution performance."
                };
            })
            .OrderByDescending(x => x.MetricValue)
            .Take(12)
            .ToList();

        var overall = rows.Count == 0 ? 0m : Math.Round(rows.Average(x => x.MetricValue), 2);

        return new KpiDrilldownDto
        {
            MetricId = "mttr",
            Title = "MTTR Root Causes",
            Summary = $"Average segmented MTTR: {overall:F2} minutes",
            GeneratedAtUtc = DateTime.UtcNow,
            Rows = rows
        };
    }

    private static KpiDrilldownDto BuildFcrDrilldown(
        IReadOnlyList<Ticket> tickets,
        IReadOnlyDictionary<Guid, string> categories)
    {
        var resolved = tickets
            .Where(x => IsResolvedStatus(x.Status))
            .ToList();

        var total = resolved.Count;

        var rows = resolved
            .GroupBy(x => categories.TryGetValue(x.CategoryId, out var name) ? name : "Uncategorized")
            .Select(group =>
            {
                var resolvedAtFirstContact = group.Count(x =>
                    x.Comments.Count(comment => !comment.IsInternal && comment.AuthorUserId != x.CustomerId) <= 1);

                var fcr = SafePercent(resolvedAtFirstContact, group.Count());
                var count = group.Count();

                return new KpiDrilldownRowDto
                {
                    Dimension = "Category",
                    Segment = group.Key,
                    MetricValue = fcr,
                    TicketCount = count,
                    SharePercent = SafePercent(count, total),
                    Insight = $"{resolvedAtFirstContact} tickets resolved at first contact."
                };
            })
            .OrderByDescending(x => x.MetricValue)
            .Take(12)
            .ToList();

        var overall = rows.Count == 0 ? 0m : Math.Round(rows.Average(x => x.MetricValue), 2);

        return new KpiDrilldownDto
        {
            MetricId = "fcr",
            Title = "FCR Root Causes",
            Summary = $"Average segmented FCR: {overall:F2}%",
            GeneratedAtUtc = DateTime.UtcNow,
            Rows = rows
        };
    }

    private async Task<KpiDrilldownDto> BuildCsatDrilldownAsync(
        IReadOnlyList<Ticket> tickets,
        CancellationToken cancellationToken)
    {
        var ticketLookup = tickets.ToDictionary(x => x.Id, x => x);

        var csatLogs = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action == CsatActionName
                && x.EntityType == nameof(Ticket)
                && x.EntityId.HasValue
                && ticketLookup.Keys.Contains(x.EntityId.Value))
            .ToListAsync(cancellationToken);

        var items = csatLogs
            .Where(x => x.EntityId.HasValue)
            .Select(x =>
            {
                if (!TryExtractCsatScore(x.MetadataJson, out var score))
                {
                    return (Valid: false, Score: 0, Source: TicketSource.ContactForm);
                }

                var source = ticketLookup.TryGetValue(x.EntityId!.Value, out var ticket)
                    ? ticket.Source
                    : TicketSource.ContactForm;

                return (Valid: true, Score: score, Source: source);
            })
            .Where(x => x.Valid)
            .ToList();

        var total = items.Count;

        var rows = items
            .GroupBy(x => x.Source)
            .Select(group =>
            {
                var average = Convert.ToDecimal(Math.Round(group.Average(x => x.Score), 2));
                var positive = group.Count(x => x.Score >= 4);
                var count = group.Count();

                return new KpiDrilldownRowDto
                {
                    Dimension = "Channel",
                    Segment = group.Key.ToString(),
                    MetricValue = average,
                    TicketCount = count,
                    SharePercent = SafePercent(count, total),
                    Insight = $"Positive CSAT (4-5): {SafePercent(positive, count):F2}%"
                };
            })
            .OrderByDescending(x => x.MetricValue)
            .Take(12)
            .ToList();

        var overall = rows.Count == 0 ? 0m : Math.Round(rows.Average(x => x.MetricValue), 2);

        return new KpiDrilldownDto
        {
            MetricId = "csat",
            Title = "CSAT Root Causes",
            Summary = $"Average segmented CSAT: {overall:F2} / 5",
            GeneratedAtUtc = DateTime.UtcNow,
            Rows = rows
        };
    }

    private static KpiDrilldownDto BuildWorkloadDrilldown(
        IReadOnlyList<Ticket> tickets,
        IReadOnlyDictionary<Guid, string> users)
    {
        var active = tickets
            .Where(x => IsActiveTicket(x) && x.AssignedAgentId.HasValue)
            .ToList();

        var total = active.Count;

        var rows = active
            .GroupBy(x => x.AssignedAgentId!.Value)
            .Select(group =>
            {
                var count = group.Count();
                var utilization = Math.Round(Math.Min(100m, (count / (decimal)AgentCapacityBaseline) * 100m), 2);

                return new KpiDrilldownRowDto
                {
                    Dimension = "Agent technique",
                    Segment = users.TryGetValue(group.Key, out var name) ? name : "Agent technique",
                    MetricValue = utilization,
                    TicketCount = count,
                    SharePercent = SafePercent(count, total),
                    Insight = $"Active assigned tickets: {count}"
                };
            })
            .OrderByDescending(x => x.MetricValue)
            .Take(12)
            .ToList();

        var overall = rows.Count == 0 ? 0m : Math.Round(rows.Average(x => x.MetricValue), 2);

        return new KpiDrilldownDto
        {
            MetricId = "workload",
            Title = "Workload Root Causes",
            Summary = $"Average segmented utilization: {overall:F2}%",
            GeneratedAtUtc = DateTime.UtcNow,
            Rows = rows
        };
    }

    private static bool IsResolvedStatus(TicketStatus status)
    {
        return status == TicketStatus.Solved || status == TicketStatus.Closed;
    }

    private static bool IsActiveTicket(SupportSphere.Domain.Entities.Ticket ticket)
    {
        if (ticket.IsDeleted || ticket.IsSpam || ticket.IsArchived)
        {
            return false;
        }

        return ticket.Status == TicketStatus.Open
            || ticket.Status == TicketStatus.Pending
            || ticket.Status == TicketStatus.OnHold;
    }

    private static decimal SafePercent(int numerator, int denominator)
    {
        return denominator == 0
            ? 0m
            : Math.Round((numerator / (decimal)denominator) * 100m, 2);
    }

    private bool IsEscalationCandidate(Ticket ticket, DateTime now, SlaPolicySettingsDto settings)
    {
        if (ticket.Priority == TicketPriority.Critical
            && !ticket.AssignedAgentId.HasValue
            && ticket.CreatedDateUtc <= now.AddMinutes(-settings.CriticalUnassignedEscalationMinutes))
        {
            return true;
        }

        if (!ticket.SlaDeadlineUtc.HasValue)
        {
            return false;
        }

        var riskLead = _slaPolicyService.GetRiskLeadTime(settings, ticket.Priority, ticket.Source);
        return ticket.SlaDeadlineUtc.Value < now
            || ticket.SlaDeadlineUtc.Value <= now.Add(riskLead);
    }

    private static bool TryExtractCsatScore(string? metadataJson, out int score)
    {
        score = 0;
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(metadataJson);
            if (!document.RootElement.TryGetProperty("score", out var scoreElement)
                || scoreElement.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            var parsed = scoreElement.GetInt32();
            if (parsed < 1 || parsed > 5)
            {
                return false;
            }

            score = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
