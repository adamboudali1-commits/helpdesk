using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Mail;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Automation;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class AutomationService : IAutomationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly SupportSphereDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AutomationService> _logger;

    public AutomationService(
        IUnitOfWork unitOfWork,
        SupportSphereDbContext context,
        INotificationService notificationService,
        IEmailSender emailSender,
        ILogger<AutomationService> logger)
    {
        _unitOfWork = unitOfWork;
        _context = context;
        _notificationService = notificationService;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task EvaluateRulesAsync(Ticket ticket, RuleTriggerType trigger, CancellationToken cancellationToken = default)
    {
        var rules = await _unitOfWork.AutomationRules.GetEnabledByTriggerAsync(trigger, cancellationToken);
        if (rules.Count == 0)
        {
            return;
        }

        var hasChanges = false;

        foreach (var rule in rules)
        {
            try
            {
                if (!EvaluateCondition(rule.ConditionJson, ticket))
                {
                    continue;
                }

                var actionResult = await ApplyActionAsync(rule.ActionJson, ticket, cancellationToken);
                if (actionResult)
                {
                    hasChanges = true;
                }

                rule.LastRunAtUtc = DateTime.UtcNow;
                rule.ExecutionCount += 1;
                hasChanges = true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Automation rule {RuleName} failed", rule.Name);
            }
        }

        if (hasChanges)
        {
            ticket.UpdatedDateUtc = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<AutomationRuleDto>> GetRulesAsync(CancellationToken cancellationToken = default)
    {
        var rules = await _unitOfWork.AutomationRules.Query()
            .AsNoTracking()
            .OrderBy(x => x.PriorityOrder)
            .ToListAsync(cancellationToken);

        return rules.Select(x => new AutomationRuleDto
        {
            Id = x.Id,
            Name = x.Name,
            Description = x.Description,
            Trigger = x.Trigger,
            IsEnabled = x.IsEnabled,
            ConditionJson = x.ConditionJson,
            ActionJson = x.ActionJson,
            PriorityOrder = x.PriorityOrder,
            LastRunAtUtc = x.LastRunAtUtc,
            ExecutionCount = x.ExecutionCount
        }).ToList();
    }

    public async Task<AutomationRuleDto?> GetRuleByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var rule = await _unitOfWork.AutomationRules.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (rule == null)
        {
            return null;
        }

        return new AutomationRuleDto
        {
            Id = rule.Id,
            Name = rule.Name,
            Description = rule.Description,
            Trigger = rule.Trigger,
            IsEnabled = rule.IsEnabled,
            ConditionJson = rule.ConditionJson,
            ActionJson = rule.ActionJson,
            PriorityOrder = rule.PriorityOrder,
            LastRunAtUtc = rule.LastRunAtUtc,
            ExecutionCount = rule.ExecutionCount
        };
    }

    public async Task UpsertRuleAsync(AutomationRuleDto dto, CancellationToken cancellationToken = default)
    {
        AutomationRule entity;
        if (dto.Id == Guid.Empty)
        {
            entity = new AutomationRule
            {
                Name = dto.Name,
                Description = dto.Description,
                Trigger = dto.Trigger,
                IsEnabled = dto.IsEnabled,
                ConditionJson = dto.ConditionJson,
                ActionJson = dto.ActionJson,
                PriorityOrder = dto.PriorityOrder
            };
            await _unitOfWork.AutomationRules.AddAsync(entity, cancellationToken);
        }
        else
        {
            entity = await _unitOfWork.AutomationRules.GetByIdAsync(dto.Id, cancellationToken)
                ?? throw new KeyNotFoundException("Automation rule not found.");

            entity.Name = dto.Name;
            entity.Description = dto.Description;
            entity.Trigger = dto.Trigger;
            entity.IsEnabled = dto.IsEnabled;
            entity.ConditionJson = dto.ConditionJson;
            entity.ActionJson = dto.ActionJson;
            entity.PriorityOrder = dto.PriorityOrder;
            entity.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetRuleEnabledAsync(Guid id, bool isEnabled, CancellationToken cancellationToken = default)
    {
        var rule = await _unitOfWork.AutomationRules.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("Automation rule not found.");

        rule.IsEnabled = isEnabled;
        rule.UpdatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> DuplicateRuleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var source = await _unitOfWork.AutomationRules.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("Automation rule not found.");

        var nextPriority = await _unitOfWork.AutomationRules.Query()
            .AsNoTracking()
            .Select(x => (int?)x.PriorityOrder)
            .MaxAsync(cancellationToken) ?? 0;

        var copy = new AutomationRule
        {
            Name = $"{source.Name} (Copy)",
            Description = source.Description,
            Trigger = source.Trigger,
            IsEnabled = false,
            ConditionJson = source.ConditionJson,
            ActionJson = source.ActionJson,
            PriorityOrder = nextPriority + 1
        };

        await _unitOfWork.AutomationRules.AddAsync(copy, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return copy.Id;
    }

    public async Task DeleteRuleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var rule = await _unitOfWork.AutomationRules.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException("Automation rule not found.");

        _unitOfWork.AutomationRules.Remove(rule);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ReorderRulesAsync(IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken = default)
    {
        if (orderedIds.Count == 0)
        {
            return;
        }

        var allRules = await _unitOfWork.AutomationRules.Query()
            .OrderBy(x => x.PriorityOrder)
            .ToListAsync(cancellationToken);

        var rulesById = allRules.ToDictionary(x => x.Id);
        var visited = new HashSet<Guid>();
        var order = 1;

        foreach (var id in orderedIds)
        {
            if (!rulesById.TryGetValue(id, out var rule) || !visited.Add(id))
            {
                continue;
            }

            rule.PriorityOrder = order++;
            rule.UpdatedAtUtc = DateTime.UtcNow;
        }

        foreach (var rule in allRules)
        {
            if (!visited.Contains(rule.Id))
            {
                rule.PriorityOrder = order++;
                rule.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static bool EvaluateCondition(string conditionJson, Ticket ticket)
    {
        if (string.IsNullOrWhiteSpace(conditionJson) || conditionJson == "{}")
        {
            return true;
        }

        using var document = JsonDocument.Parse(conditionJson);
        var root = document.RootElement;

        if (root.TryGetProperty("priorityEquals", out var priorityElement)
            && Enum.TryParse<TicketPriority>(priorityElement.GetString(), true, out var expectedPriority)
            && ticket.Priority != expectedPriority)
        {
            return false;
        }

        if (root.TryGetProperty("statusEquals", out var statusElement)
            && Enum.TryParse<TicketStatus>(statusElement.GetString(), true, out var expectedStatus)
            && ticket.Status != expectedStatus)
        {
            return false;
        }

        if (root.TryGetProperty("hoursWithoutReplyGreaterThan", out var hoursElement)
            && hoursElement.ValueKind == JsonValueKind.Number)
        {
            var hours = hoursElement.GetInt32();
            var lastUpdate = ticket.UpdatedDateUtc ?? ticket.CreatedDateUtc;
            if (DateTime.UtcNow - lastUpdate <= TimeSpan.FromHours(hours))
            {
                return false;
            }
        }

        if (TryGetStringProperty(root, "tagContains", out var tagContains)
            && !ticket.TicketTags.Any(x => x.Tag != null
                && x.Tag.Name.Contains(tagContains, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (TryGetStringProperty(root, "tagNotContains", out var tagNotContains)
            && ticket.TicketTags.Any(x => x.Tag != null
                && x.Tag.Name.Contains(tagNotContains, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return true;
    }

    private async Task<bool> ApplyActionAsync(string actionJson, Ticket ticket, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actionJson) || actionJson == "{}")
        {
            return false;
        }

        var hasChanges = false;
        using var document = JsonDocument.Parse(actionJson);
        var root = document.RootElement;

        if (root.TryGetProperty("delayHours", out var delayElement)
            && delayElement.ValueKind == JsonValueKind.Number)
        {
            var delayHours = Math.Max(0, delayElement.GetInt32());
            if (delayHours > 0)
            {
                var lastUpdate = ticket.UpdatedDateUtc ?? ticket.CreatedDateUtc;
                if (DateTime.UtcNow - lastUpdate < TimeSpan.FromHours(delayHours))
                {
                    return false;
                }
            }
        }

        if (root.TryGetProperty("assignToRole", out var roleElement))
        {
            var roleName = roleElement.GetString();
            if (!string.IsNullOrWhiteSpace(roleName))
            {
                var userId = await GetFirstUserIdInRoleAsync(roleName, cancellationToken);
                if (userId.HasValue && ticket.AssignedAgentId != userId.Value)
                {
                    ticket.AssignedAgentId = userId.Value;
                    var autoAssignHistory = new TicketHistory
                    {
                        TicketId = ticket.Id,
                        EventType = "AutoAssigned",
                        OldValue = "System",
                        NewValue = roleName,
                        PerformedByUserId = Guid.Empty,
                        PerformedByDisplayName = "Automation",
                        OccurredAtUtc = DateTime.UtcNow
                    };
                    ticket.History.Add(autoAssignHistory);
                    _context.Entry(autoAssignHistory).State = EntityState.Added;
                    hasChanges = true;
                }
            }
        }

        if (root.TryGetProperty("setPriority", out var priorityElement)
            && Enum.TryParse<TicketPriority>(priorityElement.GetString(), true, out var newPriority)
            && ticket.Priority != newPriority)
        {
            ticket.Priority = newPriority;
            hasChanges = true;
        }

        if (root.TryGetProperty("setStatus", out var statusElement)
            && Enum.TryParse<TicketStatus>(statusElement.GetString(), true, out var newStatus)
            && ticket.Status != newStatus)
        {
            ticket.Status = newStatus;
            hasChanges = true;
        }

        if (root.TryGetProperty("addTag", out var tagElement))
        {
            var tagName = tagElement.GetString();
            if (!string.IsNullOrWhiteSpace(tagName))
            {
                hasChanges = await EnsureTicketTagAsync(ticket, tagName, cancellationToken) || hasChanges;
            }
        }

        if (root.TryGetProperty("sendReminder", out var reminderElement)
            && reminderElement.ValueKind == JsonValueKind.True)
        {
            await _notificationService.NotifyTicketUpdateAsync(ticket, "Reminder: ticket has not received a response and needs attention.", cancellationToken);
        }

        if (TryGetStringProperty(root, "sendEmailTemplate", out var emailTemplate))
        {
            var message = emailTemplate.Equals("feedbackRequest", StringComparison.OrdinalIgnoreCase)
                ? "Please rate your recent support experience."
                : $"Automation email template '{emailTemplate}' dispatched.";

            await _notificationService.NotifyTicketUpdateAsync(ticket, message, cancellationToken);
        }

        if (TryGetStringProperty(root, "sendEmailTo", out var recipients))
        {
            await SendDirectAutomationEmailAsync(root, recipients, ticket, cancellationToken);
        }

        return hasChanges;
    }

    private static bool TryGetStringProperty(JsonElement root, string propertyName, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(propertyName, out var element)
            || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var parsed = element.GetString();
        if (string.IsNullOrWhiteSpace(parsed))
        {
            return false;
        }

        value = parsed.Trim();
        return true;
    }

    private async Task SendDirectAutomationEmailAsync(
        JsonElement root,
        string recipientsRaw,
        Ticket ticket,
        CancellationToken cancellationToken)
    {
        var recipients = ParseRecipients(recipientsRaw);
        if (recipients.Count == 0)
        {
            return;
        }

        var subjectTemplate = TryGetStringProperty(root, "sendEmailSubject", out var configuredSubject)
            ? configuredSubject
            : "[SupportSphere] New ticket {TicketNumber}";

        var bodyTemplate = TryGetStringProperty(root, "sendEmailBody", out var configuredBody)
            ? configuredBody
            : "A new ticket has been created in SupportSphere.\n\nTicket: {TicketNumber}\nTitle: {Title}\nPriority: {Priority}\nStatus: {Status}\nDescription:\n{Description}\n\nPlease review it in the dashboard.";

        var subject = ApplyTicketTemplate(subjectTemplate, ticket);
        var bodyText = ApplyTicketTemplate(bodyTemplate, ticket);
        var encodedBody = WebUtility.HtmlEncode(bodyText).Replace("\r\n", "<br/>").Replace("\n", "<br/>");
        var bodyHtml =
            $"<p>{encodedBody}</p><p><a href=\"/Tickets/Details/{ticket.Id}\">Open ticket</a></p>";

        foreach (var recipient in recipients)
        {
            await _emailSender.SendEmailAsync(recipient, subject, bodyHtml, cancellationToken);
        }
    }

    private static IReadOnlyList<string> ParseRecipients(string recipientsRaw)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tokens = recipientsRaw.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var token in tokens)
        {
            try
            {
                var address = new MailAddress(token);
                set.Add(address.Address);
            }
            catch (FormatException)
            {
                continue;
            }
        }

        return set.ToList();
    }

    private static string ApplyTicketTemplate(string template, Ticket ticket)
    {
        return template
            .Replace("{TicketNumber}", ticket.TicketNumber, StringComparison.OrdinalIgnoreCase)
            .Replace("{Title}", ticket.Title, StringComparison.OrdinalIgnoreCase)
            .Replace("{Priority}", ticket.Priority.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Status}", ticket.Status.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Description}", ticket.Description, StringComparison.OrdinalIgnoreCase)
            .Replace("{CategoryId}", ticket.CategoryId.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<Guid?> GetFirstUserIdInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        var normalized = roleName.ToUpperInvariant();
        return await (
                from user in _context.Users
                join userRole in _context.UserRoles on user.Id equals userRole.UserId
                join role in _context.Roles on userRole.RoleId equals role.Id
                where role.NormalizedName == normalized && user.IsActive
                orderby user.DisplayName
                select user.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<bool> EnsureTicketTagAsync(Ticket ticket, string tagName, CancellationToken cancellationToken)
    {
        var normalized = tagName.Trim().ToLowerInvariant();
        var tag = await _context.Tags.FirstOrDefaultAsync(x => x.Name == normalized, cancellationToken);
        if (tag == null)
        {
            tag = new Tag
            {
                Name = normalized,
                IsSystemTag = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            await _context.Tags.AddAsync(tag, cancellationToken);
        }

        if (ticket.TicketTags.Any(x => x.TagId == tag.Id))
        {
            return false;
        }

        var ticketTag = new TicketTag
        {
            TicketId = ticket.Id,
            TagId = tag.Id,
            Tag = tag
        };
        ticket.TicketTags.Add(ticketTag);
        _context.Entry(ticketTag).State = EntityState.Added;

        return true;
    }
}
