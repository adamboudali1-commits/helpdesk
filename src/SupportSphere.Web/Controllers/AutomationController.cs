using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using System.Text.Json;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Automation;
using SupportSphere.Web;
using SupportSphere.Web.ViewModels.Automation;

namespace SupportSphere.Web.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AutomationController : Controller
{
    private readonly IAutomationService _automationService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AutomationController(IAutomationService automationService, IStringLocalizer<SharedResource> localizer)
    {
        _automationService = automationService;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var model = new AutomationRulesPageViewModel
        {
            Rules = await _automationService.GetRulesAsync(HttpContext.RequestAborted),
            NewRule = new AutomationRuleDto { IsEnabled = true }
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(string? template = null)
    {
        var rules = await _automationService.GetRulesAsync(HttpContext.RequestAborted);
        var nextPriority = rules.Count == 0 ? 1 : rules.Max(x => x.PriorityOrder) + 1;

        var model = new AutomationRuleDto
        {
            IsEnabled = true,
            PriorityOrder = nextPriority,
            ConditionJson = "{}",
            ActionJson = "{}"
        };

        ApplyTemplate(model, template);
        ViewData["IsEdit"] = false;
        ViewData["Title"] = _localizer["Créer une règle"].Value;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var model = await _automationService.GetRuleByIdAsync(id, HttpContext.RequestAborted);
        if (model == null)
        {
            TempData["Error"] = _localizer["Règle introuvable."].Value;
            return RedirectToAction(nameof(Index));
        }

        ViewData["IsEdit"] = true;
        ViewData["Title"] = _localizer["Édition"].Value;
        return View("Create", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(AutomationRuleDto rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Name))
        {
            TempData["Error"] = _localizer["Le nom de la règle est requis."].Value;
            return rule.Id == Guid.Empty
                ? RedirectToAction(nameof(Create))
                : RedirectToAction(nameof(Edit), new { id = rule.Id });
        }

        rule.ConditionJson = string.IsNullOrWhiteSpace(rule.ConditionJson) ? "{}" : rule.ConditionJson.Trim();
        rule.ActionJson = string.IsNullOrWhiteSpace(rule.ActionJson) ? "{}" : rule.ActionJson.Trim();

        if (!IsValidJson(rule.ConditionJson) || !IsValidJson(rule.ActionJson))
        {
            TempData["Error"] = _localizer["Les valeurs de condition et d'action doivent être au format JSON valide."].Value;
            return rule.Id == Guid.Empty
                ? RedirectToAction(nameof(Create))
                : RedirectToAction(nameof(Edit), new { id = rule.Id });
        }

        await _automationService.UpsertRuleAsync(rule, HttpContext.RequestAborted);
        TempData["Success"] = _localizer["Règle d'automatisation enregistrée."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id, bool isEnabled)
    {
        try
        {
            await _automationService.SetRuleEnabledAsync(id, isEnabled, HttpContext.RequestAborted);
            return Json(new { success = true, isEnabled });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { success = false, message = _localizer["Règle introuvable."].Value });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(Guid id)
    {
        try
        {
            var newId = await _automationService.DuplicateRuleAsync(id, HttpContext.RequestAborted);
            return Json(new { success = true, id = newId });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { success = false, message = _localizer["Règle introuvable."].Value });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            await _automationService.DeleteRuleAsync(id, HttpContext.RequestAborted);
            return Json(new { success = true });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { success = false, message = _localizer["Règle introuvable."].Value });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder(string orderedIds)
    {
        if (string.IsNullOrWhiteSpace(orderedIds))
        {
            return BadRequest(new { success = false, message = _localizer["Aucun ordre de règle soumis."].Value });
        }

        var ids = new List<Guid>();
        foreach (var raw in orderedIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Guid.TryParse(raw, out var id))
            {
                return BadRequest(new { success = false, message = _localizer["La charge utile de l'ordre des règles est invalide."].Value });
            }

            ids.Add(id);
        }

        await _automationService.ReorderRulesAsync(ids, HttpContext.RequestAborted);
        return Json(new { success = true });
    }

    private static bool IsValidJson(string payload)
    {
        try
        {
            using var _ = JsonDocument.Parse(payload);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void ApplyTemplate(AutomationRuleDto model, string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return;
        }

        switch (template.Trim().ToLowerInvariant())
        {
            case "new-ticket-confirmation":
                model.Name = "New ticket confirmation";
                model.Description = "When a ticket is created, send a confirmation email to the requester.";
                model.Trigger = Domain.Enums.RuleTriggerType.OnTicketCreated;
                model.ConditionJson = "{}";
                model.ActionJson = "{\"sendEmailTemplate\":\"ticketConfirmation\"}";
                break;
            case "follow-up":
                model.Name = "Follow-up";
                model.Description = "If ticket status changes to Solved, send feedback request after 1 hour.";
                model.Trigger = Domain.Enums.RuleTriggerType.OnTicketUpdated;
                model.ConditionJson = "{\"statusEquals\":\"Solved\"}";
                model.ActionJson = "{\"delayHours\":1,\"sendEmailTemplate\":\"feedbackRequest\"}";
                break;
            case "add-tag-by-text":
                model.Name = "Add a tag based on the given text";
                model.Description = "When a tag containing urgent appears, add vip-followup tag.";
                model.Trigger = Domain.Enums.RuleTriggerType.OnTagAdded;
                model.ConditionJson = "{\"tagContains\":\"urgent\"}";
                model.ActionJson = "{\"addTag\":\"vip-followup\"}";
                break;
            case "feedback":
                model.Name = "Feedback";
                model.Description = "Prompt Customer feedback when solved tickets remain unchanged for 1 hour.";
                model.Trigger = Domain.Enums.RuleTriggerType.Scheduled;
                model.ConditionJson = "{\"statusEquals\":\"Solved\",\"hoursWithoutReplyGreaterThan\":1}";
                model.ActionJson = "{\"sendEmailTemplate\":\"feedbackRequest\"}";
                break;
        }
    }
}
