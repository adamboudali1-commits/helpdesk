using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Markdig;
using System.Text.RegularExpressions;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Ai;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Web.ViewModels.AgentWorkspace;

namespace SupportSphere.Web.Controllers;

[Authorize]
public class AgentWorkspaceController : Controller
{
    private static readonly MarkdownPipeline SafeMarkdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .DisableHtml()
        .Build();

    private static readonly Regex UnsafeHrefRegex = new("href\\s*=\\s*\"\\s*(?:javascript:|data:|vbscript:)[^\"]*\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex UnsafeSrcRegex = new("src\\s*=\\s*\"\\s*(?:javascript:|data:|vbscript:)[^\"]*\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ITicketService _ticketService;
    private readonly IAiAssistService _aiAssistService;
    private readonly SupportSphereDbContext _context;
    private readonly ICurrentUserContext _currentUser;

    public AgentWorkspaceController(ITicketService ticketService, IAiAssistService aiAssistService, SupportSphereDbContext context, ICurrentUserContext currentUser)
    {
        _ticketService = ticketService;
        _aiAssistService = aiAssistService;
        _context = context;
        _currentUser = currentUser;
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAvailability([FromForm] string status)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == _currentUser.UserId);
        if (user != null && !string.IsNullOrWhiteSpace(status))
        {
            user.AvailabilityStatus = status;
            await _context.SaveChangesAsync();
        }
        return Ok();
    }

    [Authorize(Policy = "AgentOnly")]
    public async Task<IActionResult> Index()
    {
        var openFilter = new TicketListFilter { Status = TicketStatus.Open, PageSize = 40 };
        var pendingFilter = new TicketListFilter { Status = TicketStatus.Pending, PageSize = 40 };
        var resolvedFilter = new TicketListFilter { Status = TicketStatus.Resolved, PageSize = 40 };
        var closedFilter = new TicketListFilter { Status = TicketStatus.Closed, PageSize = 40 };

        if (_currentUser.IsInRole("Agent technique"))
        {
            openFilter.AssignedAgentId = _currentUser.UserId;
            pendingFilter.AssignedAgentId = _currentUser.UserId;
            resolvedFilter.AssignedAgentId = _currentUser.UserId;
            closedFilter.AssignedAgentId = _currentUser.UserId;
        }
        else if (_currentUser.IsInRole("Utilisateur"))
        {
            openFilter.CustomerId = _currentUser.UserId;
            pendingFilter.CustomerId = _currentUser.UserId;
            resolvedFilter.CustomerId = _currentUser.UserId;
            closedFilter.CustomerId = _currentUser.UserId;
        }

        var open = await _ticketService.GetTicketsAsync(openFilter, HttpContext.RequestAborted);
        var pending = await _ticketService.GetTicketsAsync(pendingFilter, HttpContext.RequestAborted);
        var resolved = await _ticketService.GetTicketsAsync(resolvedFilter, HttpContext.RequestAborted);
        var closed = await _ticketService.GetTicketsAsync(closedFilter, HttpContext.RequestAborted);

        var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == _currentUser.UserId, HttpContext.RequestAborted);

        var model = new AgentWorkspaceViewModel
        {
            Open = open.Items,
            Pending = pending.Items,
            Resolved = resolved.Items,
            Closed = closed.Items,
            QuickReplies = await _context.CannedResponses.AsNoTracking().OrderBy(x => x.Title).Take(8).Select(x => x.Body).ToListAsync(HttpContext.RequestAborted),
            Macros = await _context.Macros.AsNoTracking().OrderBy(x => x.Name).Take(8).Select(x => x.Name).ToListAsync(HttpContext.RequestAborted),
            CurrentStatus = currentUser?.AvailabilityStatus ?? "Disponible"
        };

        return View(model);
    }

    [HttpGet]
    public IActionResult Chatbot()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Chat([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return BadRequest(new { message = "Prompt is required." });
        }

        if (request.Prompt.Length > 4000)
        {
            return BadRequest(new { message = "Prompt exceeds 4000 characters." });
        }

        var history = (request.History ?? new List<ChatTurnRequest>())
            .Where(turn => !string.IsNullOrWhiteSpace(turn.Content))
            .Select(turn => new AiChatMessageDto
            {
                Role = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user",
                Content = turn.Content.Length > 4000 ? turn.Content[..4000] : turn.Content
            })
            .ToList();

        try
        {
            var reply = await _aiAssistService.ChatAsync(request.Prompt, history, HttpContext.RequestAborted);
            var replyHtml = RenderSafeMarkdown(reply);
            return Ok(new { reply, replyHtml });
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = exception.Message });
        }
    }

    public sealed class ChatRequest
    {
        public string Prompt { get; set; } = string.Empty;
        public List<ChatTurnRequest>? History { get; set; }
    }

    public sealed class ChatTurnRequest
    {
        public string Role { get; set; } = "user";
        public string Content { get; set; } = string.Empty;
    }

    private static string RenderSafeMarkdown(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        var html = Markdown.ToHtml(markdown, SafeMarkdownPipeline);
        html = UnsafeHrefRegex.Replace(html, "href=\"#\"");
        html = UnsafeSrcRegex.Replace(html, string.Empty);

        return html;
    }
}
