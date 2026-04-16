using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using System.Text.Json;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Identity;
using SupportSphere.Web;
using SupportSphere.Web.Localization;
using SupportSphere.Web.ViewModels.Tickets;

namespace SupportSphere.Web.Controllers;

[Authorize]
public class TicketsController : Controller
{
    private const string CsatActionName = "TicketCsatSubmitted";

    private static readonly TicketStatus[] ActiveWorkStatuses =
    [
        TicketStatus.Open,
        TicketStatus.Pending,
        TicketStatus.OnHold
    ];

    private readonly ITicketService _ticketService;
    private readonly IAiAssistService _aiAssistService;
    private readonly ICurrentUserContext _currentUser;
    private readonly SupportSphereDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public TicketsController(
        ITicketService ticketService,
        IAiAssistService aiAssistService,
        ICurrentUserContext currentUser,
        SupportSphereDbContext context,
        UserManager<ApplicationUser> userManager,
        IStringLocalizer<SharedResource> localizer)
    {
        _ticketService = ticketService;
        _aiAssistService = aiAssistService;
        _currentUser = currentUser;
        _context = context;
        _userManager = userManager;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index(string? scope, TicketStatus? status, TicketPriority? priority, Guid? categoryId, string? tag, string? query, int? year, int page = 1)
    {
        var normalizedScope = NormalizeScope(scope);
        var filter = new TicketListFilter
        {
            Scope = normalizedScope,
            Status = status,
            Priority = priority,
            CategoryId = categoryId,
            Tag = tag,
            Query = query,
            Year = year,
            Page = page,
            PageSize = 20
        };

        if (_currentUser.IsInRole("Utilisateur"))
        {
            filter.CustomerId = _currentUser.UserId;
        }
        else if (_currentUser.IsInRole("Agent technique"))
        {
            filter.AssignedAgentId = _currentUser.UserId;
        }

        if (normalizedScope == "my-open" && (_currentUser.IsInRole("Agent technique") || _currentUser.IsInRole("Agent helpdesk")))
        {
            filter.AssignedAgentId = _currentUser.UserId;
        }

        if (normalizedScope == "my-tickets-7")
        {
            filter.CustomerId = _currentUser.UserId;
        }

        var tickets = await _ticketService.GetTicketsAsync(filter, HttpContext.RequestAborted);
        var model = new TicketListPageViewModel
        {
            Tickets = tickets,
            Categories = await GetCategoriesAsync(),
            AvailableTags = await GetAvailableTagsAsync(),
            SidebarCounts = await BuildSidebarCountsAsync(HttpContext.RequestAborted),
            Scope = normalizedScope,
            Status = status,
            Priority = priority,
            CategoryId = categoryId,
            Tag = tag,
            Year = year,
            Query = query
        };

        return View(model);
    }

    public async Task<IActionResult> Create()
    {
        var model = new CreateTicketViewModel
        {
            Categories = await GetCategoriesAsync(),
            SuggestedTags = CreateTicketViewModel.DefaultSuggestedTags,
            SelectedTags = Array.Empty<string>()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateTicketViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await GetCategoriesAsync();
            model.SuggestedTags = CreateTicketViewModel.DefaultSuggestedTags;
            model.SelectedTags = ParseTags(model.TagsCsv);
            return View(model);
        }

        var actor = await ResolveActorAsync();

        if (!_currentUser.IsInRole("Agent helpdesk") && !_currentUser.IsInRole("Agent technique"))
        {
            model.CategoryId = null;
            model.NewCategoryName = null;
            model.Priority = TicketPriority.Medium;
        }

        var request = new CreateTicketRequest
        {
            Title = model.Title,
            Description = model.Description,
            CategoryId = model.CategoryId,
            NewCategoryName = model.NewCategoryName,
            Priority = model.Priority,
            Source = TicketSource.ContactForm,
            InitialTags = ParseTags(model.TagsCsv)
        };

        var ticket = await _ticketService.CreateTicketAsync(request, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        if (model.Attachment is { Length: > 0 })
        {
            await using var stream = model.Attachment.OpenReadStream();
            await _ticketService.AddAttachmentAsync(ticket.Id, new AttachmentUploadRequest
            {
                FileName = model.Attachment.FileName,
                ContentType = model.Attachment.ContentType,
                Size = model.Attachment.Length,
                Content = stream
            }, actor.UserId, HttpContext.RequestAborted);
        }

        TempData["Success"] = _localizer["Ticket créé avec succès."].Value;
        return RedirectToAction(nameof(Details), new { id = ticket.Id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTag(Guid id, string tag)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.AddTagAsync(id, tag, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveTag(Guid id, string tag)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.RemoveTagAsync(id, tag, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var ticket = await _ticketService.GetTicketByIdAsync(id, HttpContext.RequestAborted);
        if (ticket == null)
        {
            return NotFound();
        }

        if (_currentUser.IsInRole("Utilisateur") && ticket.CustomerId != _currentUser.UserId)
        {
            return Forbid();
        }
        
        if (_currentUser.IsInRole("Agent technique") && ticket.AssignedAgentId != _currentUser.UserId)
        {
            return Forbid();
        }

        var existingCsat = await _context.ActivityLogs
            .AsNoTracking()
            .Where(x => x.Action == CsatActionName
                && x.EntityType == nameof(Ticket)
                && x.EntityId == ticket.Id
                && x.UserId == _currentUser.UserId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => x.MetadataJson)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        var (currentCsatScore, currentCsatComment) = ParseCsatMetadata(existingCsat);

        var model = new TicketDetailsPageViewModel
        {
            Ticket = ticket,
            AiSummary = _localizer.TicketSummaryText(ticket),
            SuggestedResponses = await _aiAssistService.GetSuggestedCannedResponsesAsync(id, HttpContext.RequestAborted),
            Agents = await GetAgentsAsync(),
            Categories = await GetCategoriesAsync(),
            CanSubmitCsat = _currentUser.IsInRole("Utilisateur")
                && ticket.CustomerId == _currentUser.UserId
                && (ticket.Status == TicketStatus.Solved || ticket.Status == TicketStatus.Closed),
            CurrentCsatScore = currentCsatScore,
            CurrentCsatComment = currentCsatComment
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitCsat(Guid id, int score, string? comment)
    {
        if (score < 1 || score > 5)
        {
            TempData["Error"] = "Le score doit être compris entre 1 et 5.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var ticket = await _ticketService.GetTicketByIdAsync(id, HttpContext.RequestAborted);
        if (ticket == null)
        {
            return NotFound();
        }

        if (!_currentUser.IsInRole("Utilisateur") || ticket.CustomerId != _currentUser.UserId)
        {
            return Forbid();
        }

        if (ticket.Status is not TicketStatus.Solved and not TicketStatus.Closed)
        {
            TempData["Error"] = "L'évaluation ne peut être soumise que pour les tickets résolus.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var normalizedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        var metadataJson = JsonSerializer.Serialize(new
        {
            score,
            comment = normalizedComment
        });

        var existing = await _context.ActivityLogs
            .FirstOrDefaultAsync(x => x.Action == CsatActionName
                && x.EntityType == nameof(Ticket)
                && x.EntityId == id
                && x.UserId == _currentUser.UserId,
                HttpContext.RequestAborted);

        if (existing == null)
        {
            await _context.ActivityLogs.AddAsync(new ActivityLog
            {
                UserId = _currentUser.UserId,
                UserDisplayName = _currentUser.DisplayName,
                Action = CsatActionName,
                EntityType = nameof(Ticket),
                EntityId = id,
                MetadataJson = metadataJson,
                CreatedAtUtc = DateTime.UtcNow
            }, HttpContext.RequestAborted);
        }
        else
        {
            existing.MetadataJson = metadataJson;
            existing.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Success"] = _localizer["Merci pour votre retour."].Value;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishDraft(Guid id)
    {
        var ticket = await _ticketService.GetTicketByIdAsync(id, HttpContext.RequestAborted);
        if (ticket == null || ticket.Status != TicketStatus.Draft)
            return NotFound();

        var actor = await ResolveActorAsync();
        
        // Ensure only the creator can publish
        if (ticket.CustomerId != actor.UserId && !_currentUser.IsInRole("Admin"))
            return Forbid();

        await _ticketService.UpdateStatusAsync(id, new UpdateTicketStatusRequest { Status = TicketStatus.Open }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        
        TempData["Success"] = _localizer["Le ticket a été validé avec succès."].Value;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(Guid id, string body, bool isInternal = false)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            TempData["Error"] = _localizer["Le commentaire ne peut pas être vide."].Value;
            return RedirectToAction(nameof(Details), new { id });
        }

        var actor = await ResolveActorAsync();
        var allowInternal = _currentUser.IsInRole("Agent technique") || _currentUser.IsInRole("Agent helpdesk");

        await _ticketService.AddCommentAsync(id, new AddTicketCommentRequest
        {
            Body = body,
            IsInternal = allowInternal && isInternal
        }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(Guid id, TicketStatus status, string? reason, bool stayOnList = false)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.UpdateStatusAsync(id, new UpdateTicketStatusRequest { Status = status, Reason = reason }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return stayOnList
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePriority(Guid id, TicketPriority priority)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.UpdatePriorityAsync(id, new UpdateTicketPriorityRequest { Priority = priority }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCategory(Guid id, Guid categoryId)
    {
        if (categoryId == Guid.Empty) return RedirectToAction(nameof(Details), new { id });
        
        var actor = await ResolveActorAsync();
        await _ticketService.UpdateCategoryAsync(id, new UpdateTicketCategoryRequest { CategoryId = categoryId }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Move(Guid id, string destination)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.MoveTicketAsync(id, new MoveTicketRequest { Destination = destination }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(Guid id, Guid agentId)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.AssignTicketAsync(id, agentId, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadAttachment(Guid id, IFormFile file)
    {
        if (file.Length == 0)
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        var actor = await ResolveActorAsync();
        await using var stream = file.OpenReadStream();
        await _ticketService.AddAttachmentAsync(id, new AttachmentUploadRequest
        {
            FileName = file.FileName,
            ContentType = file.ContentType,
            Size = file.Length,
            Content = stream
        }, actor.UserId, HttpContext.RequestAborted);

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkStatus(Guid[] ids, TicketStatus status)
    {
        var actor = await ResolveActorAsync();
        foreach (var id in ids)
        {
            await _ticketService.UpdateStatusAsync(id, new UpdateTicketStatusRequest { Status = status }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkMove(Guid[] ids, string destination)
    {
        var actor = await ResolveActorAsync();
        foreach (var id in ids)
        {
            await _ticketService.MoveTicketAsync(id, new MoveTicketRequest { Destination = destination }, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<CategoryOption>> GetCategoriesAsync()
    {
        return await _context.Categories
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new CategoryOption { Id = x.Id, Name = x.Name })
            .ToListAsync();
    }

    private async Task<IReadOnlyList<string>> GetAvailableTagsAsync()
    {
        return await _context.Tags
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => x.Name)
            .ToListAsync();
    }

    private async Task<TicketSidebarCounts> BuildSidebarCountsAsync(CancellationToken cancellationToken)
    {
        var query = _context.Tickets.AsNoTracking().AsQueryable();
        var userId = _currentUser.UserId;
        var isAgentOrAdmin = _currentUser.IsInRole("Agent technique") || _currentUser.IsInRole("Agent helpdesk");

        if (_currentUser.IsInRole("Utilisateur"))
        {
            query = query.Where(x => x.CustomerId == userId);
        }
        else if (_currentUser.IsInRole("Agent technique"))
        {
            query = query.Where(x => x.AssignedAgentId == userId);
        }

        var inbox = query.Where(x => !x.IsArchived && !x.IsSpam && !x.IsDeleted);
        var counts = new TicketSidebarCounts
        {
            AllRecent = await inbox.CountAsync(cancellationToken),
            TicketsToHandle = await inbox.CountAsync(x => ActiveWorkStatuses.Contains(x.Status), cancellationToken),
            Undelivered = await inbox.CountAsync(x => !x.AssignedAgentId.HasValue && ActiveWorkStatuses.Contains(x.Status), cancellationToken),
            MyTickets7Days = await query.CountAsync(x => x.CustomerId == userId && !x.IsArchived && !x.IsSpam && !x.IsDeleted && x.CreatedDateUtc >= DateTime.UtcNow.AddDays(-7), cancellationToken),
            Manage = await inbox.CountAsync(cancellationToken),
            Open = await inbox.CountAsync(x => x.Status == TicketStatus.Open, cancellationToken),
            Pending = await inbox.CountAsync(x => x.Status == TicketStatus.Pending, cancellationToken),
            OnHold = await inbox.CountAsync(x => x.Status == TicketStatus.OnHold, cancellationToken),
            Solved = await inbox.CountAsync(x => x.Status == TicketStatus.Solved || x.Status == TicketStatus.Resolved, cancellationToken),
            Closed = await inbox.CountAsync(x => x.Status == TicketStatus.Closed, cancellationToken),
            Archive = await query.CountAsync(x => x.IsArchived && !x.IsSpam && !x.IsDeleted, cancellationToken),
            Spam = await query.CountAsync(x => x.IsSpam && !x.IsDeleted, cancellationToken),
            Trash = await query.CountAsync(x => x.IsDeleted, cancellationToken)
        };

        counts.MyOpenTickets = isAgentOrAdmin
            ? await inbox.CountAsync(x => x.AssignedAgentId == userId && ActiveWorkStatuses.Contains(x.Status), cancellationToken)
            : await inbox.CountAsync(x => x.CustomerId == userId && ActiveWorkStatuses.Contains(x.Status), cancellationToken);

        return counts;
    }

    private static string NormalizeScope(string? scope)
    {
        var normalized = (scope ?? "all-recent").Trim().ToLowerInvariant();
        return normalized switch
        {
            "all-recent" or "tickets-to-handle" or "my-open" or "undelivered" or "my-tickets-7" or "manage" or "archive" or "spam" or "trash" => normalized,
            _ => "all-recent"
        };
    }

    private async Task<IReadOnlyList<AgentOption>> GetAgentsAsync()
    {
        var agents = await _userManager.GetUsersInRoleAsync("Agent technique");
        var admins = await _userManager.GetUsersInRoleAsync("Agent helpdesk");

        return agents
            .Concat(admins)
            .DistinctBy(x => x.Id)
            .OrderBy(x => x.DisplayName)
            .Select(x => new AgentOption
            {
                Id = x.Id,
                Name = x.DisplayName
            })
            .ToList();
    }

    private IReadOnlyList<string> ParseTags(string? csv)
    {
        return (csv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<(Guid UserId, string DisplayName)> ResolveActorAsync()
    {
        if (_currentUser.IsAuthenticated && _currentUser.UserId != Guid.Empty)
        {
            return (_currentUser.UserId, _currentUser.DisplayName);
        }

        var fallback = await _context.Users.AsNoTracking().FirstAsync();
        return (fallback.Id, fallback.DisplayName);
    }

    private static (int? Score, string? Comment) ParseCsatMetadata(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return (null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(metadataJson);
            if (!document.RootElement.TryGetProperty("score", out var scoreElement)
                || scoreElement.ValueKind != JsonValueKind.Number)
            {
                return (null, null);
            }

            var score = scoreElement.GetInt32();
            string? comment = null;

            if (document.RootElement.TryGetProperty("comment", out var commentElement)
                && commentElement.ValueKind == JsonValueKind.String)
            {
                comment = commentElement.GetString();
            }

            if (score < 1 || score > 5)
            {
                return (null, null);
            }

            return (score, comment);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }
}
