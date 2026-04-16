using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace SupportSphere.Web.Controllers;

public class LocalizationController : Controller
{
    [HttpGet]
    public IActionResult SetLanguage(string? returnUrl = null)
    {
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture("fr")),
            new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = false,
                SameSite = SameSiteMode.Lax
            });

        var safeReturnUrl = SanitizeReturnUrl(returnUrl);
        if (!Url.IsLocalUrl(safeReturnUrl))
        {
            safeReturnUrl = Url.Action("Index", "Dashboard") ?? "/";
        }

        return LocalRedirect(safeReturnUrl);
    }

    private static string SanitizeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith('/'))
        {
            return "/";
        }

        var fragmentIndex = returnUrl.IndexOf('#');
        var fragment = fragmentIndex >= 0 ? returnUrl[fragmentIndex..] : string.Empty;
        var withoutFragment = fragmentIndex >= 0 ? returnUrl[..fragmentIndex] : returnUrl;

        var queryIndex = withoutFragment.IndexOf('?');
        var path = queryIndex >= 0 ? withoutFragment[..queryIndex] : withoutFragment;
        var query = queryIndex >= 0 ? withoutFragment[(queryIndex + 1)..] : string.Empty;

        if (string.IsNullOrEmpty(query))
        {
            return path + fragment;
        }

        var parsedQuery = QueryHelpers.ParseQuery(query);
        var queryBuilder = new QueryBuilder();

        foreach (var pair in parsedQuery)
        {
            if (string.Equals(pair.Key, "culture", StringComparison.OrdinalIgnoreCase)
                || string.Equals(pair.Key, "ui-culture", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var value in pair.Value)
            {
                if (value is not null)
                {
                    queryBuilder.Add(pair.Key, value);
                }
            }
        }

        return path + queryBuilder.ToQueryString() + fragment;
    }
}
