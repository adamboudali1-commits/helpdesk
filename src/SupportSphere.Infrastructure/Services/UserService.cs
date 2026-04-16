using System.Linq;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Users;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Identity;

namespace SupportSphere.Infrastructure.Services;

public class UserService : IUserService
{
    private static readonly string[] ManagedRoles = ["Agent helpdesk", "Agent technique", "Utilisateur"];

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly SupportSphereDbContext _context;
    private readonly ILogger<UserService> _logger;

    public UserService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        SupportSphereDbContext context,
        ILogger<UserService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _logger = logger;
    }

    public async Task<PagedResult<UserDto>> GetUsersAsync(UserListFilter filter, CancellationToken cancellationToken = default)
    {
        var query = _context.Users
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim();
            query = query.Where(x => x.FullName.Contains(term) || (x.Email != null && x.Email.Contains(term)));
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(x => x.IsActive == filter.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            var normalized = filter.Role.Trim().ToUpperInvariant();
            var role = await _context.Roles
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.NormalizedName == normalized, cancellationToken);

            if (role == null)
            {
                return new PagedResult<UserDto>
                {
                    Items = Array.Empty<UserDto>(),
                    TotalCount = 0,
                    Page = filter.Page,
                    PageSize = filter.PageSize
                };
            }

            var userRoles = _context.Set<IdentityUserRole<Guid>>().Where(ur => ur.RoleId == role.Id);
            query = query.Where(u => userRoles.Any(ur => ur.UserId == u.Id));
        }

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 10, 100);
        var totalCount = await query.CountAsync(cancellationToken);

        var users = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(x => x.Id).ToList();
        var userRolesLookup = await BuildUserRoleLookupAsync(userIds, cancellationToken);

        var items = users.Select(u => MapUser(u, userRolesLookup.TryGetValue(u.Id, out var roles)
            ? roles
            : Array.Empty<string>())).ToList();

        return new PagedResult<UserDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<UserDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, cancellationToken);

        if (user == null)
        {
            return null;
        }

        var userRolesLookup = await BuildUserRoleLookupAsync(new[] { id }, cancellationToken);
        userRolesLookup.TryGetValue(id, out var roles);
        return MapUser(user, roles ?? Array.Empty<string>());
    }

    public async Task<UserDto> CreateUserAsync(CreateUserRequest request, Guid performedByUserId, CancellationToken cancellationToken = default)
    {
        var existing = await _userManager.FindByEmailAsync(request.Email);
        if (existing != null && !existing.IsDeleted)
        {
            throw new InvalidOperationException("Email already in use.");
        }

        var normalizedRole = NormalizeRole(request.Role);
        if (!await _roleManager.RoleExistsAsync(normalizedRole))
        {
            throw new InvalidOperationException($"Role '{normalizedRole}' does not exist.");
        }

        var user = existing ?? new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            CreatedAtUtc = DateTime.UtcNow
        };

        user.FullName = request.FullName.Trim();
        user.DisplayName = user.FullName;
        user.IsActive = request.IsActive;
        user.IsDeleted = false;

        IdentityResult createResult;
        if (existing == null)
        {
            createResult = await _userManager.CreateAsync(user, request.Password);
        }
        else
        {
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                throw new InvalidOperationException(string.Join("; ", updateResult.Errors.Select(x => x.Description)));
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            createResult = await _userManager.ResetPasswordAsync(user, token, request.Password);
        }

        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", createResult.Errors.Select(x => x.Description)));
        }

        await AssignManagedRoleAsync(user, normalizedRole);
        _logger.LogInformation("User {Email} created by {Actor}", user.Email, performedByUserId);

        return await GetByIdAsync(user.Id, cancellationToken)
            ?? MapUser(user, new[] { normalizedRole });
    }

    public async Task<UserDto> UpdateUserAsync(Guid userId, UpdateUserRequest request, Guid performedByUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        if (user.IsDeleted)
        {
            throw new InvalidOperationException("Cannot update a deleted user.");
        }

        user.FullName = request.FullName.Trim();
        user.DisplayName = user.FullName;
        user.IsActive = request.IsActive;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", updateResult.Errors.Select(x => x.Description)));
        }

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var passwordResult = await _userManager.ResetPasswordAsync(user, token, request.NewPassword);
            if (!passwordResult.Succeeded)
            {
                throw new InvalidOperationException(string.Join("; ", passwordResult.Errors.Select(x => x.Description)));
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var normalizedRole = NormalizeRole(request.Role);
            await AssignManagedRoleAsync(user, normalizedRole);
        }

        _logger.LogInformation("User {UserId} updated by {Actor}", user.Id, performedByUserId);
        return await GetByIdAsync(user.Id, cancellationToken)
            ?? throw new InvalidOperationException("User disappeared after update.");
    }

    public async Task DeactivateUserAsync(Guid userId, Guid performedByUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        user.IsActive = false;
        await _userManager.UpdateAsync(user);
        _logger.LogInformation("User {UserId} deactivated by {Actor}", user.Id, performedByUserId);
    }

    public async Task AssignRoleAsync(Guid userId, string role, Guid performedByUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        var normalizedRole = NormalizeRole(role);
        await AssignManagedRoleAsync(user, normalizedRole);
        _logger.LogInformation("Role {Role} assigned to {UserId} by {Actor}", normalizedRole, user.Id, performedByUserId);
    }

    public async Task SoftDeleteUserAsync(Guid userId, Guid performedByUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        user.IsDeleted = true;
        user.IsActive = false;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
        }

        _logger.LogInformation("User {UserId} soft deleted by {Actor}", user.Id, performedByUserId);
    }

    private async Task AssignManagedRoleAsync(ApplicationUser user, string role)
    {
        foreach (var managedRole in ManagedRoles)
        {
            if (await _userManager.IsInRoleAsync(user, managedRole))
            {
                await _userManager.RemoveFromRoleAsync(user, managedRole);
            }
        }

        if (!await _roleManager.RoleExistsAsync(role))
        {
            throw new InvalidOperationException($"Role '{role}' does not exist.");
        }

        await _userManager.AddToRoleAsync(user, role);
    }

    private static string NormalizeRole(string role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return "Agent technique"; // default support staff role
        }

        role = role.Trim();
        var match = ManagedRoles.FirstOrDefault(r => r.Equals(role, StringComparison.OrdinalIgnoreCase));
        if (match == null)
        {
            throw new InvalidOperationException($"Role '{role}' is not supported.");
        }

        return match;
    }

    private async Task<Dictionary<Guid, IReadOnlyList<string>>> BuildUserRoleLookupAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<string>>();
        }

        var lookup = await (from ur in _context.Set<IdentityUserRole<Guid>>()
                            join r in _context.Roles on ur.RoleId equals r.Id
                            where ids.Contains(ur.UserId)
                            select new { ur.UserId, r.Name })
            .GroupBy(x => x.UserId)
            .ToDictionaryAsync(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(x => x.Name ?? string.Empty).ToList(),
                cancellationToken);

        return lookup;
    }

    private static UserDto MapUser(ApplicationUser user, IReadOnlyList<string> roles)
    {
        return new UserDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            IsActive = user.IsActive,
            IsDeleted = user.IsDeleted,
            CreatedAtUtc = user.CreatedAtUtc,
            Roles = roles
        };
    }
}
