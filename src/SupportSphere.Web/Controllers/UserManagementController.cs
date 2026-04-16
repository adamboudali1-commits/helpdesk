using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Users;
using SupportSphere.Web.Localization;
using SupportSphere.Web.ViewModels.UserManagement;

namespace SupportSphere.Web.Controllers;

[Authorize(Roles = "Agent helpdesk")]
public class UserManagementController : Controller
{
    private readonly IUserService _userService;
    private readonly ICurrentUserContext _currentUser;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<UserManagementController> _logger;

    public UserManagementController(
        IUserService userService,
        ICurrentUserContext currentUser,
        IStringLocalizer<SharedResource> localizer,
        ILogger<UserManagementController> logger)
    {
        _userService = userService;
        _currentUser = currentUser;
        _localizer = localizer;
        _logger = logger;
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(string? query, string? role, string? status, int page = 1)
    {
        var filter = new UserListFilter
        {
            Query = query,
            Role = NormalizeRoleFilter(role),
            IsActive = NormalizeStatusFilter(status),
            Page = Math.Max(1, page),
            PageSize = 15
        };

        var viewModel = await BuildIndexViewModelAsync(filter, query, role, status, new UserFormViewModel());
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = "Form")] UserFormViewModel form)
    {
        if (!form.Id.HasValue && string.IsNullOrWhiteSpace(form.Password))
        {
            ModelState.AddModelError("Form.Password", _localizer["Le mot de passe est requis pour les nouveaux utilisateurs."].Value);
        }

        if (!ModelState.IsValid)
        {
            var filter = new UserListFilter
            {
                Page = 1,
                PageSize = 15
            };

            var viewModel = await BuildIndexViewModelAsync(filter, null, "all", "all", form);
            ViewData["Error"] = _localizer["Veuillez corriger les erreurs surlignées."].Value;
            return View(nameof(Index), viewModel);
        }

        try
        {
            if (form.Id.HasValue)
            {
                await _userService.UpdateUserAsync(form.Id.Value, new UpdateUserRequest
                {
                    FullName = form.FullName,
                    Role = form.Role,
                    IsActive = form.IsActive,
                    NewPassword = form.Password
                }, _currentUser.UserId, HttpContext.RequestAborted);
                TempData["Success"] = _localizer["Utilisateur mis à jour."].Value;
            }
            else
            {
                await _userService.CreateUserAsync(new CreateUserRequest
                {
                    FullName = form.FullName,
                    Email = form.Email,
                    Password = form.Password!,
                    Role = form.Role,
                    IsActive = form.IsActive
                }, _currentUser.UserId, HttpContext.RequestAborted);
                TempData["Success"] = _localizer["Utilisateur créé."].Value;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save user");
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(Guid id, bool activate)
    {
        try
        {
            if (activate)
            {
                var user = await _userService.GetByIdAsync(id, HttpContext.RequestAborted)
                    ?? throw new InvalidOperationException("User not found.");

                var role = user.Roles.FirstOrDefault() ?? "Utilisateur";
                await _userService.UpdateUserAsync(id, new UpdateUserRequest
                {
                    FullName = user.FullName,
                    Role = role,
                    IsActive = true
                }, _currentUser.UserId, HttpContext.RequestAborted);
            }
            else
            {
                await _userService.DeactivateUserAsync(id, _currentUser.UserId, HttpContext.RequestAborted);
            }

            TempData["Success"] = activate
                ? _localizer["Utilisateur activé."].Value
                : _localizer["Utilisateur désactivé."].Value;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle user status");
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            await _userService.SoftDeleteUserAsync(id, _currentUser.UserId, HttpContext.RequestAborted);
            TempData["Success"] = _localizer["Utilisateur supprimé."].Value;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete user");
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private static string? NormalizeRoleFilter(string? role)
    {
        if (string.IsNullOrWhiteSpace(role) || role.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return role;
    }

    private static bool? NormalizeStatusFilter(string? status)
    {
        return status?.ToLowerInvariant() switch
        {
            "active" => true,
            "inactive" => false,
            _ => null
        };
    }

    private static UserSummaryViewModel MapToSummary(UserDto dto)
    {
        return new UserSummaryViewModel
        {
            Id = dto.Id,
            FullName = dto.FullName,
            Email = dto.Email,
            IsActive = dto.IsActive,
            Roles = dto.Roles,
            CreatedAtUtc = dto.CreatedAtUtc
        };
    }

    private async Task<UserManagementPageViewModel> BuildIndexViewModelAsync(
        UserListFilter filter,
        string? query,
        string? role,
        string? status,
        UserFormViewModel form)
    {
        var result = await _userService.GetUsersAsync(filter, HttpContext.RequestAborted);
        return new UserManagementPageViewModel
        {
            Users = result.Items.Select(MapToSummary).ToList(),
            Pagination = new PaginationViewModel
            {
                Page = result.Page,
                PageSize = result.PageSize,
                TotalCount = result.TotalCount
            },
            Query = query,
            RoleFilter = string.IsNullOrWhiteSpace(role) ? "all" : role,
            StatusFilter = string.IsNullOrWhiteSpace(status) ? "all" : status,
            Form = form
        };
    }
}
