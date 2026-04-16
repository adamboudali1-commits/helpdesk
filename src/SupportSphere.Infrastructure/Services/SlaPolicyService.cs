using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class SlaPolicyService : ISlaPolicyService
{
    private const string PolicyActionName = "SlaPolicySettingsUpdated";
    private const string PolicyEntityType = "SlaPolicy";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly SupportSphereDbContext _context;

    public SlaPolicyService(SupportSphereDbContext context)
    {
        _context = context;
    }

    public async Task<SlaPolicySettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var metadataJson = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action == PolicyActionName && x.EntityType == PolicyEntityType)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => x.MetadataJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return CreateDefaultSettings();
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<SlaPolicySettingsDto>(metadataJson, JsonOptions);
            return NormalizeSettings(parsed);
        }
        catch (JsonException)
        {
            return CreateDefaultSettings();
        }
    }

    public async Task<SlaPolicySettingsDto> SaveSettingsAsync(
        SlaPolicySettingsDto settings,
        Guid actorUserId,
        string actorDisplayName,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeSettings(settings);
        normalized.UpdatedAtUtc = DateTime.UtcNow;
        normalized.UpdatedByDisplayName = actorDisplayName;

        var metadataJson = JsonSerializer.Serialize(normalized);
        await _context.ActivityLogs.AddAsync(new ActivityLog
        {
            UserId = actorUserId == Guid.Empty ? null : actorUserId,
            UserDisplayName = actorDisplayName,
            Action = PolicyActionName,
            EntityType = PolicyEntityType,
            MetadataJson = metadataJson,
            CreatedAtUtc = DateTime.UtcNow
        }, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        return normalized;
    }

    public TimeSpan GetFirstResponseTarget(SlaPolicySettingsDto settings, TicketPriority priority, TicketSource source)
    {
        var priorityPolicy = GetPriorityPolicy(settings, priority);
        var channelPolicy = GetChannelPolicy(settings, source);

        var minutes = priorityPolicy.FirstResponseMinutes + channelPolicy.FirstResponseBufferMinutes;
        return TimeSpan.FromMinutes(Math.Max(1, minutes));
    }

    public TimeSpan GetResolutionTarget(SlaPolicySettingsDto settings, TicketPriority priority, TicketSource source)
    {
        var priorityPolicy = GetPriorityPolicy(settings, priority);
        var channelPolicy = GetChannelPolicy(settings, source);

        var minutes = priorityPolicy.ResolutionMinutes + channelPolicy.ResolutionBufferMinutes;
        return TimeSpan.FromMinutes(Math.Max(1, minutes));
    }

    public TimeSpan GetRiskLeadTime(SlaPolicySettingsDto settings, TicketPriority priority, TicketSource source)
    {
        var priorityPolicy = GetPriorityPolicy(settings, priority);
        var channelPolicy = GetChannelPolicy(settings, source);

        var minutes = priorityPolicy.RiskLeadMinutes + channelPolicy.RiskLeadBufferMinutes;
        return TimeSpan.FromMinutes(Math.Max(1, minutes));
    }

    private static SlaPolicySettingsDto NormalizeSettings(SlaPolicySettingsDto? settings)
    {
        var normalized = settings ?? CreateDefaultSettings();

        var defaultSettings = CreateDefaultSettings();
        var inputPriorityPolicies = normalized.PriorityPolicies ?? new List<SlaPriorityPolicyDto>();
        var inputChannelPolicies = normalized.ChannelPolicies ?? new List<SlaChannelPolicyDto>();

        normalized.PriorityPolicies = Enum.GetValues<TicketPriority>()
            .Select(priority =>
            {
            var input = inputPriorityPolicies.FirstOrDefault(x => x.Priority == priority);
                var fallback = defaultSettings.PriorityPolicies.First(x => x.Priority == priority);

                return new SlaPriorityPolicyDto
                {
                    Priority = priority,
                    FirstResponseMinutes = ClampMinutes(input?.FirstResponseMinutes ?? fallback.FirstResponseMinutes, 5, 4320),
                    ResolutionMinutes = ClampMinutes(input?.ResolutionMinutes ?? fallback.ResolutionMinutes, 5, 10080),
                    RiskLeadMinutes = ClampMinutes(input?.RiskLeadMinutes ?? fallback.RiskLeadMinutes, 5, 1440)
                };
            })
            .ToList();

        normalized.ChannelPolicies = Enum.GetValues<TicketSource>()
            .Select(source =>
            {
                var input = inputChannelPolicies.FirstOrDefault(x => x.Source == source);
                var fallback = defaultSettings.ChannelPolicies.First(x => x.Source == source);

                return new SlaChannelPolicyDto
                {
                    Source = source,
                    FirstResponseBufferMinutes = ClampMinutes(input?.FirstResponseBufferMinutes ?? fallback.FirstResponseBufferMinutes, 0, 240),
                    ResolutionBufferMinutes = ClampMinutes(input?.ResolutionBufferMinutes ?? fallback.ResolutionBufferMinutes, 0, 720),
                    RiskLeadBufferMinutes = ClampMinutes(input?.RiskLeadBufferMinutes ?? fallback.RiskLeadBufferMinutes, 0, 240)
                };
            })
            .ToList();

        normalized.CriticalUnassignedEscalationMinutes = ClampMinutes(normalized.CriticalUnassignedEscalationMinutes, 5, 180);
        normalized.EscalationCooldownMinutes = ClampMinutes(normalized.EscalationCooldownMinutes, 5, 360);

        return normalized;
    }

    private static int ClampMinutes(int value, int min, int max)
    {
        return Math.Clamp(value <= 0 ? min : value, min, max);
    }

    private static SlaPriorityPolicyDto GetPriorityPolicy(SlaPolicySettingsDto settings, TicketPriority priority)
    {
        return settings.PriorityPolicies.FirstOrDefault(x => x.Priority == priority)
            ?? CreateDefaultSettings().PriorityPolicies.First(x => x.Priority == priority);
    }

    private static SlaChannelPolicyDto GetChannelPolicy(SlaPolicySettingsDto settings, TicketSource source)
    {
        return settings.ChannelPolicies.FirstOrDefault(x => x.Source == source)
            ?? CreateDefaultSettings().ChannelPolicies.First(x => x.Source == source);
    }

    private static SlaPolicySettingsDto CreateDefaultSettings()
    {
        return new SlaPolicySettingsDto
        {
            PriorityPolicies =
            [
                new SlaPriorityPolicyDto { Priority = TicketPriority.Critical, FirstResponseMinutes = 15, ResolutionMinutes = 240, RiskLeadMinutes = 60 },
                new SlaPriorityPolicyDto { Priority = TicketPriority.High, FirstResponseMinutes = 30, ResolutionMinutes = 480, RiskLeadMinutes = 120 },
                new SlaPriorityPolicyDto { Priority = TicketPriority.Medium, FirstResponseMinutes = 120, ResolutionMinutes = 1440, RiskLeadMinutes = 240 },
                new SlaPriorityPolicyDto { Priority = TicketPriority.Low, FirstResponseMinutes = 240, ResolutionMinutes = 2880, RiskLeadMinutes = 480 }
            ],
            ChannelPolicies =
            [
                new SlaChannelPolicyDto { Source = TicketSource.ContactForm, FirstResponseBufferMinutes = 0, ResolutionBufferMinutes = 0, RiskLeadBufferMinutes = 0 },
                new SlaChannelPolicyDto { Source = TicketSource.Email, FirstResponseBufferMinutes = 10, ResolutionBufferMinutes = 60, RiskLeadBufferMinutes = 10 },
                new SlaChannelPolicyDto { Source = TicketSource.LiveChat, FirstResponseBufferMinutes = 0, ResolutionBufferMinutes = 0, RiskLeadBufferMinutes = 0 },
                new SlaChannelPolicyDto { Source = TicketSource.Api, FirstResponseBufferMinutes = 5, ResolutionBufferMinutes = 30, RiskLeadBufferMinutes = 5 }
            ],
            CriticalUnassignedEscalationMinutes = 15,
            EscalationCooldownMinutes = 60,
            EnableInAppEscalation = true,
            EnableEmailEscalation = true,
            EnableWebhookEscalation = true,
            UpdatedByDisplayName = "System"
        };
    }
}
