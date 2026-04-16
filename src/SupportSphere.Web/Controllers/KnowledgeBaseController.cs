using Markdig;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.KnowledgeBase;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Web;
using SupportSphere.Web.Localization;
using SupportSphere.Web.ViewModels.KnowledgeBase;
using SupportSphere.Web.ViewModels.Tickets;
using System.Text.RegularExpressions;

namespace SupportSphere.Web.Controllers;

public class KnowledgeBaseController : Controller
{
    private readonly IKnowledgeBaseService _knowledgeBaseService;
    private readonly SupportSphereDbContext _context;
    private readonly ICurrentUserContext _currentUser;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public KnowledgeBaseController(
        IKnowledgeBaseService knowledgeBaseService,
        SupportSphereDbContext context,
        ICurrentUserContext currentUser,
        IStringLocalizer<SharedResource> localizer)
    {
        _knowledgeBaseService = knowledgeBaseService;
        _context = context;
        _currentUser = currentUser;
        _localizer = localizer;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(string? query, Guid? categoryId, string? tag, string? sort = "relevance", int page = 1)
    {
        page = page < 1 ? 1 : page;
        sort = NormalizeSort(sort);
        tag = string.IsNullOrWhiteSpace(tag) ? null : tag.Trim().ToLowerInvariant();

        var result = await _knowledgeBaseService.SearchAsync(query, categoryId, tag, sort, page, 12, HttpContext.RequestAborted);
        var featured = await _knowledgeBaseService.SearchAsync(null, null, null, "helpful", 1, 4, HttpContext.RequestAborted);

        var model = new KnowledgeBaseIndexViewModel
        {
            Articles = result,
            Categories = await GetCategoriesAsync(),
            AvailableTags = await GetAvailableKnowledgeTagsAsync(),
            FeaturedArticles = featured.Items,
            Query = query,
            CategoryId = categoryId,
            Tag = tag,
            Sort = sort
        };

        return View(model);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Article(string slug)
    {
        var article = await _knowledgeBaseService.GetBySlugAsync(slug, HttpContext.RequestAborted);
        if (article == null)
        {
            return NotFound();
        }

        var related = await _knowledgeBaseService.SearchAsync(null, article.CategoryId, null, "helpful", 1, 8, HttpContext.RequestAborted);
        var localizedMarkdown = _localizer.TextOrDefault($"SeedMarkdown.{article.Slug}", article.ContentMarkdown);
        var pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .DisableHtml()
            .Build();

        ViewData["HtmlContent"] = Markdown.ToHtml(localizedMarkdown, pipeline);
        ViewData["RelatedArticles"] = related.Items.Where(x => x.Id != article.Id).Take(4).ToList();
        ViewData["ReadingMinutes"] = Math.Max(1, localizedMarkdown.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 220);
        ViewData["Headings"] = ExtractHeadings(localizedMarkdown);
        return View(article);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rate(Guid id, bool isHelpful, string? reason)
    {
        await _knowledgeBaseService.RateArticleAsync(id, _currentUser.UserId, isHelpful, reason, HttpContext.RequestAborted);
        return Redirect(Request.Headers.Referer.ToString());
    }

    [Authorize(Policy = "AgentOnly")]
    public async Task<IActionResult> Edit(Guid? id)
    {
        var model = new KnowledgeBaseEditorViewModel
        {
            Categories = await GetCategoriesAsync()
        };

        if (!id.HasValue)
        {
            return View(model);
        }

        var article = await _context.KnowledgeBaseArticles
            .Include(x => x.ArticleTags)
                .ThenInclude(x => x.Tag)
            .FirstOrDefaultAsync(x => x.Id == id.Value, HttpContext.RequestAborted);

        if (article == null)
        {
            return NotFound();
        }

        model.Id = article.Id;
        model.Title = article.Title;
        model.Slug = article.Slug;
        model.Summary = article.Summary;
        model.ContentMarkdown = article.ContentMarkdown;
        model.CategoryId = article.CategoryId;
        model.IsPublished = article.IsPublished;
        model.TagsCsv = string.Join(", ", article.ArticleTags.Select(x => x.Tag!.Name));

        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = "AgentOnly")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(KnowledgeBaseEditorViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await GetCategoriesAsync();
            return View(model);
        }

        var request = new UpsertKnowledgeArticleRequest
        {
            Id = model.Id,
            Title = model.Title,
            Slug = NormalizeSlug(string.IsNullOrWhiteSpace(model.Slug) ? model.Title : model.Slug),
            Summary = model.Summary,
            ContentMarkdown = model.ContentMarkdown,
            CategoryId = model.CategoryId,
            IsPublished = model.IsPublished,
            Tags = (model.TagsCsv ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            ChangeSummary = model.ChangeSummary
        };

        try
        {
            var article = await _knowledgeBaseService.UpsertAsync(request, _currentUser.UserId, HttpContext.RequestAborted);
            return RedirectToAction(nameof(Article), new { slug = article.Slug });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.Slug), ex.Message);
            model.Categories = await GetCategoriesAsync();
            return View(model);
        }
    }

    private async Task<IReadOnlyList<CategoryOption>> GetCategoriesAsync()
    {
        return await _context.Categories
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new CategoryOption { Id = x.Id, Name = x.Name })
            .ToListAsync();
    }

    private async Task<IReadOnlyList<string>> GetAvailableKnowledgeTagsAsync()
    {
        return await _context.KnowledgeBaseArticles
            .AsNoTracking()
            .Where(x => x.IsPublished)
            .SelectMany(x => x.ArticleTags)
            .Where(x => x.Tag != null)
            .Select(x => x.Tag!.Name)
            .Distinct()
            .OrderBy(x => x)
            .Take(24)
            .ToListAsync();
    }

    private static string NormalizeSort(string? sort)
    {
        var normalized = string.IsNullOrWhiteSpace(sort) ? "relevance" : sort.Trim().ToLowerInvariant();
        return normalized is "relevance" or "newest" or "helpful" or "popular"
            ? normalized
            : "relevance";
    }

    private static string NormalizeSlug(string value)
    {
        var trimmed = value.Trim().ToLowerInvariant();
        var chars = trimmed.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
        var collapsed = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length > 220 ? collapsed[..220] : collapsed;
    }

    private static IReadOnlyList<string> ExtractHeadings(string markdown)
    {
        return Regex.Matches(markdown, "^##\\s+(.+)$", RegexOptions.Multiline)
            .Select(x => x.Groups[1].Value.Trim())
            .Where(x => x.Length > 0)
            .Take(10)
            .ToList();
    }
}
