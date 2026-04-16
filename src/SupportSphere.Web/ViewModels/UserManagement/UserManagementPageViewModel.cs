using System.ComponentModel.DataAnnotations;

namespace SupportSphere.Web.ViewModels.UserManagement;

public class UserManagementPageViewModel
{
    public IReadOnlyList<UserSummaryViewModel> Users { get; set; } = Array.Empty<UserSummaryViewModel>();
    public PaginationViewModel Pagination { get; set; } = new();
    public string? Query { get; set; }
    public string RoleFilter { get; set; } = "all";
    public string StatusFilter { get; set; } = "all";
    public IReadOnlyList<string> AvailableRoles { get; set; } = ["Agent helpdesk", "Agent technique", "Utilisateur"];
    public UserFormViewModel Form { get; set; } = new();
}

public class UserSummaryViewModel
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public DateTime CreatedAtUtc { get; set; }
}

public class PaginationViewModel
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public class UserFormViewModel
{
    public Guid? Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = "Agent technique";

    public bool IsActive { get; set; } = true;

    [MinLength(8)]
    public string? Password { get; set; }
}
