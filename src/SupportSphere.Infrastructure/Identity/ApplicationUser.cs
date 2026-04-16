using Microsoft.AspNetCore.Identity;

namespace SupportSphere.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    private string _displayName = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string DisplayName
    {
        get => string.IsNullOrWhiteSpace(_displayName) ? FullName : _displayName;
        set => _displayName = value;
    }

    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string AvailabilityStatus { get; set; } = "Disponible";
}
