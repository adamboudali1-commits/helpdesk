using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Identity;
using SupportSphere.Web;
using SupportSphere.Web.Localization;
using SupportSphere.Web.Security;

namespace SupportSphere.Web.Controllers.Api;

[ApiController]
[Route("api/tickets")]
[ApiKeyOrJwtAuthorize]
public class TicketsApiController : ControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly IAiAssistService _aiAssistService;
    private readonly ICurrentUserContext _currentUser;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SupportSphereDbContext _context;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public TicketsApiController(
        ITicketService ticketService,
        IAiAssistService aiAssistService,
        ICurrentUserContext currentUser,
        UserManager<ApplicationUser> userManager,
        SupportSphereDbContext context,
        IStringLocalizer<SharedResource> localizer)
    {
        _ticketService = ticketService;
        _aiAssistService = aiAssistService;
        _currentUser = currentUser;
        _userManager = userManager;
        _context = context;
        _localizer = localizer;
    }

    [HttpGet]
    public async Task<IActionResult> Get(string? scope, TicketStatus? status, TicketPriority? priority, string? tag, string? query, int page = 1, Guid? customerId = null)
    {
        var filter = new TicketListFilter
        {
            Scope = scope,
            Status = status,
            Priority = priority,
            Tag = tag,
            Query = query,
            Page = page,
            PageSize = 25,
            CustomerId = customerId
        };

        if (_currentUser.IsInRole("Utilisateur"))
        {
            filter.CustomerId = _currentUser.UserId;
        }
        else if (_currentUser.IsInRole("Agent technique"))
        {
            filter.AssignedAgentId = _currentUser.UserId;
        }

        var tickets = await _ticketService.GetTicketsAsync(filter, HttpContext.RequestAborted);
        return Ok(tickets);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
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

        return Ok(ticket);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTicketRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        request.Source = TicketSource.Api;
        var actor = await ResolveActorAsync();
        var ticket = await _ticketService.CreateTicketAsync(request, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return CreatedAtAction(nameof(GetById), new { id = ticket.Id }, ticket);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateTicketStatusRequest request)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.UpdateStatusAsync(id, request, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return NoContent();
    }

    [HttpPut("{id:guid}/priority")]
    public async Task<IActionResult> UpdatePriority(Guid id, [FromBody] UpdateTicketPriorityRequest request)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.UpdatePriorityAsync(id, request, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return NoContent();
    }

    [HttpPut("{id:guid}/move")]
    public async Task<IActionResult> Move(Guid id, [FromBody] MoveTicketRequest request)
    {
        var actor = await ResolveActorAsync();
        await _ticketService.MoveTicketAsync(id, request, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return NoContent();
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<IActionResult> AddComment(Guid id, [FromBody] AddTicketCommentRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var actor = await ResolveActorAsync();
        await _ticketService.AddCommentAsync(id, request, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return Ok(new { message = _localizer["Comment added."] });
    }

    [HttpPost("{id:guid}/tags")]
    public async Task<IActionResult> AddTag(Guid id, [FromBody] AddTicketTagRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var actor = await ResolveActorAsync();
        var ticket = await _ticketService.AddTagAsync(id, request.TagName, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return Ok(ticket);
    }

    [HttpDelete("{id:guid}/tags/{tagName}")]
    public async Task<IActionResult> RemoveTag(Guid id, string tagName)
    {
        var actor = await ResolveActorAsync();
        var ticket = await _ticketService.RemoveTagAsync(id, tagName, actor.UserId, actor.DisplayName, HttpContext.RequestAborted);
        return Ok(ticket);
    }

    [HttpGet("{id:guid}/ai")]
    public async Task<IActionResult> GetAiAssist(Guid id)
    {
        var ticket = await _ticketService.GetTicketByIdAsync(id, HttpContext.RequestAborted);
        if (ticket == null)
        {
            return NotFound(new { message = _localizer["Ticket not found."] });
        }

        if (_currentUser.IsInRole("Utilisateur") && ticket.CustomerId != _currentUser.UserId)
        {
            return Forbid();
        }

        if (_currentUser.IsInRole("Agent technique") && ticket.AssignedAgentId != _currentUser.UserId)
        {
            return Forbid();
        }

        var summary = _localizer.TicketSummaryText(ticket);
        var responses = await _aiAssistService.GetSuggestedCannedResponsesAsync(id, HttpContext.RequestAborted);
        return Ok(new
        {
            summary,
            responses
        });
    }

    private async Task<(Guid UserId, string DisplayName)> ResolveActorAsync()
    {
        if (_currentUser.IsAuthenticated && _currentUser.UserId != Guid.Empty)
        {
            return (_currentUser.UserId, _currentUser.DisplayName);
        }

        var customers = await _userManager.GetUsersInRoleAsync("Utilisateur");
        var fallback = customers.FirstOrDefault() ?? await _context.Users.AsNoTracking().FirstAsync(HttpContext.RequestAborted);
        return (fallback.Id, fallback.DisplayName);
    }
}
