using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.KnowledgeBase;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Web;
using SupportSphere.Web.Security;

namespace SupportSphere.Web.Controllers.Api;

[ApiController]
[Route("api/knowledge-base")]
public class KnowledgeBaseApiController : ControllerBase
{
    private readonly IKnowledgeBaseService _knowledgeBaseService;
    private readonly ICurrentUserContext _currentUser;
    private readonly SupportSphereDbContext _context;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public KnowledgeBaseApiController(
        IKnowledgeBaseService knowledgeBaseService,
        ICurrentUserContext currentUser,
        SupportSphereDbContext context,
        IStringLocalizer<SharedResource> localizer)
    {
        _knowledgeBaseService = knowledgeBaseService;
        _currentUser = currentUser;
        _context = context;
        _localizer = localizer;
    }

    [HttpGet]
    public async Task<IActionResult> Search(string? query, Guid? categoryId, string? tag, string? sort = "relevance", int page = 1, int pageSize = 20)
    {
        sort = NormalizeSort(sort);
        tag = string.IsNullOrWhiteSpace(tag) ? null : tag.Trim().ToLowerInvariant();
        var articles = await _knowledgeBaseService.SearchAsync(query, categoryId, tag, sort, page, pageSize, HttpContext.RequestAborted);
        return Ok(articles);
    }

    [HttpGet("{slug}")]
    public async Task<IActionResult> GetBySlug(string slug)
    {
        var article = await _knowledgeBaseService.GetBySlugAsync(slug, HttpContext.RequestAborted);
        return article == null ? NotFound() : Ok(article);
    }

    [HttpPost]
    [ApiKeyOrJwtAuthorize]
    public async Task<IActionResult> Upsert([FromBody] UpsertKnowledgeArticleRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (HttpContext.User.Identity?.IsAuthenticated == true
            && !_currentUser.IsInRole("Agent helpdesk")
            && !_currentUser.IsInRole("Agent technique"))
        {
            return Forbid();
        }

        var actorId = _currentUser.UserId;
        if (actorId == Guid.Empty)
        {
            actorId = await _context.Users.AsNoTracking().Select(x => x.Id).FirstAsync(HttpContext.RequestAborted);
        }

        var article = await _knowledgeBaseService.UpsertAsync(request, actorId, HttpContext.RequestAborted);
        return Ok(article);
    }

    [HttpPost("{id:guid}/rate")]
    [ApiKeyOrJwtAuthorize]
    public async Task<IActionResult> Rate(Guid id, bool helpful = true)
    {
        var actorId = _currentUser.UserId;
        if (actorId == Guid.Empty)
        {
            actorId = await _context.Users.AsNoTracking().Select(x => x.Id).FirstAsync(HttpContext.RequestAborted);
        }

        await _knowledgeBaseService.RateArticleAsync(id, actorId, helpful, null, HttpContext.RequestAborted);
        return Ok(new { message = _localizer["Rating submitted."] });
    }

    private static string NormalizeSort(string? sort)
    {
        var normalized = string.IsNullOrWhiteSpace(sort) ? "relevance" : sort.Trim().ToLowerInvariant();
        return normalized is "relevance" or "newest" or "helpful" or "popular"
            ? normalized
            : "relevance";
    }
}
