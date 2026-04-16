using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Web;

namespace SupportSphere.Web.Security;

public class ApiKeyOrJwtAuthorizeAttribute : TypeFilterAttribute
{
    public ApiKeyOrJwtAuthorizeAttribute()
        : base(typeof(ApiKeyOrJwtAuthorizeFilter))
    {
    }
}

public class ApiKeyOrJwtAuthorizeFilter : IAsyncAuthorizationFilter
{
    private readonly IApiKeyService _apiKeyService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public ApiKeyOrJwtAuthorizeFilter(IApiKeyService apiKeyService, IStringLocalizer<SharedResource> localizer)
    {
        _apiKeyService = apiKeyService;
        _localizer = localizer;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            return;
        }

        if (!context.HttpContext.Request.Headers.TryGetValue("X-Api-Key", out var apiKeyHeader))
        {
            context.Result = new UnauthorizedObjectResult(new { message = _localizer["JWT token or X-Api-Key header is required."] });
            return;
        }

        var isValid = await _apiKeyService.ValidateAsync(apiKeyHeader.ToString(), context.HttpContext.RequestAborted);
        if (!isValid)
        {
            context.Result = new UnauthorizedObjectResult(new { message = _localizer["Invalid API key."] });
        }
    }
}
