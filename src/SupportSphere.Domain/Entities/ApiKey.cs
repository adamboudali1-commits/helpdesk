using System.ComponentModel.DataAnnotations;
using SupportSphere.Domain.Common;

namespace SupportSphere.Domain.Entities;

public class ApiKey : BaseEntity
{
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(256)]
    public string HashedKey { get; set; } = string.Empty;

    [MaxLength(250)]
    public string ScopesCsv { get; set; } = string.Empty;

    public DateTime? ExpiresAtUtc { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
}
