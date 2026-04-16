using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Identity;
using SupportSphere.Web.Models.Api;
using SupportSphere.Web.Security;

namespace SupportSphere.Web.Controllers.Api;

[ApiController]
[Route("api/channels")]
[ApiKeyOrJwtAuthorize]
public class ChannelsApiController : ControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SupportSphereDbContext _context;

    public ChannelsApiController(
        ITicketService ticketService,
        UserManager<ApplicationUser> userManager,
        SupportSphereDbContext context)
    {
        _ticketService = ticketService;
        _userManager = userManager;
        _context = context;
    }

    [HttpPost("email")]
    public async Task<IActionResult> IngestEmail([FromBody] EmailIngestionRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var actor = await ResolveCustomerByEmailAsync(request.SenderEmail);
        var categoryId = request.CategoryId ?? await _context.Categories.Select(x => x.Id).FirstAsync(HttpContext.RequestAborted);

        var ticket = await _ticketService.CreateTicketAsync(new CreateTicketRequest
        {
            Title = request.Subject,
            Description = request.Body,
            CategoryId = categoryId,
            Priority = request.Priority,
            Source = TicketSource.Email,
            ExternalChannelReference = $"email-{Guid.NewGuid():N}"
        }, actor.Id, actor.DisplayName, HttpContext.RequestAborted);

        return Ok(ticket);
    }

    [HttpPost("live-chat")]
    public async Task<IActionResult> IngestLiveChat([FromBody] LiveChatIngestionRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var customers = await _userManager.GetUsersInRoleAsync("Utilisateur");
        var actor = customers.FirstOrDefault() ?? await _context.Users.FirstAsync(HttpContext.RequestAborted);
        var categoryId = request.CategoryId ?? await _context.Categories.Select(x => x.Id).FirstAsync(HttpContext.RequestAborted);

        var ticket = await _ticketService.CreateTicketAsync(new CreateTicketRequest
        {
            Title = request.Subject,
            Description = request.Message,
            CategoryId = categoryId,
            Priority = request.Priority,
            Source = TicketSource.LiveChat,
            ExternalChannelReference = $"api-chat-{Guid.NewGuid():N}"
        }, actor.Id, actor.DisplayName, HttpContext.RequestAborted);

        return Ok(ticket);
    }

    private async Task<ApplicationUser> ResolveCustomerByEmailAsync(string email)
    {
        var existing = await _userManager.FindByEmailAsync(email);
        if (existing != null)
        {
            return existing;
        }

        var fallbackCustomers = await _userManager.GetUsersInRoleAsync("Utilisateur");
        return fallbackCustomers.FirstOrDefault() ?? await _context.Users.FirstAsync(HttpContext.RequestAborted);
    }
}
