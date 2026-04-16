using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using System.Text.Json;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Web;
using SupportSphere.Web.ViewModels.Settings;

namespace SupportSphere.Web.Controllers;

[Authorize(Policy = "AdminOnly")]
public class SlaSettingsController : Controller
{
    private const string PolicyActionName = "SlaPolicySettingsUpdated";
    private const string PolicyEntityType = "SlaPolicy";

    private readonly ISlaPolicyService _slaPolicyService;
    private readonly SupportSphereDbContext _context;
    private readonly ICurrentUserContext _currentUser;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public SlaSettingsController(
        ISlaPolicyService slaPolicyService,
        SupportSphereDbContext context,
        ICurrentUserContext currentUser,
        IStringLocalizer<SharedResource> localizer)
    {
        _slaPolicyService = slaPolicyService;
        _context = context;
        _currentUser = currentUser;
        _localizer = localizer;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var settings = await _slaPolicyService.GetSettingsAsync(HttpContext.RequestAborted);
        return View(settings);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(SlaPolicySettingsDto model)
    {
        var actorUserId = _currentUser.UserId == Guid.Empty ? Guid.Empty : _currentUser.UserId;
        var actorName = string.IsNullOrWhiteSpace(_currentUser.DisplayName) ? "Agent helpdesk" : _currentUser.DisplayName;

        await _slaPolicyService.SaveSettingsAsync(model, actorUserId, actorName, HttpContext.RequestAborted);
        TempData["Success"] = _localizer["Paramètres de politique SLA enregistrés."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> History(int take = 30)
    {
        var safeTake = Math.Clamp(take, 10, 100);

        var logs = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action == PolicyActionName && x.EntityType == PolicyEntityType)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(safeTake)
            .ToListAsync(HttpContext.RequestAborted);

        var entries = logs.Select(log =>
        {
            var snapshot = ParseSnapshot(log.MetadataJson);
            return new SlaPolicyHistoryEntryViewModel
            {
                OccurredAtUtc = log.CreatedAtUtc,
                Actor = string.IsNullOrWhiteSpace(log.UserDisplayName) ? _localizer["Système"].Value : log.UserDisplayName,
                Summary = BuildSummary(snapshot),
                Snapshot = snapshot
            };
        }).ToList();

        return View(new SlaPolicyHistoryPageViewModel
        {
            Entries = entries,
            LoadedCount = entries.Count
        });
    }

    private SlaPolicySettingsDto ParseSnapshot(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return new SlaPolicySettingsDto();
        }

        try
        {
            return JsonSerializer.Deserialize<SlaPolicySettingsDto>(metadataJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new SlaPolicySettingsDto();
        }
        catch (JsonException)
        {
            return new SlaPolicySettingsDto();
        }
    }

    private string BuildSummary(SlaPolicySettingsDto snapshot)
    {
        var critical = snapshot.PriorityPolicies.FirstOrDefault(x => x.Priority == Domain.Enums.TicketPriority.Critical);
        var high = snapshot.PriorityPolicies.FirstOrDefault(x => x.Priority == Domain.Enums.TicketPriority.High);

        return $"Critical FR: {critical?.FirstResponseMinutes ?? 0} min, Critical RES: {critical?.ResolutionMinutes ?? 0} min, High RES: {high?.ResolutionMinutes ?? 0} min, Cooldown: {snapshot.EscalationCooldownMinutes} min";
    }
}
