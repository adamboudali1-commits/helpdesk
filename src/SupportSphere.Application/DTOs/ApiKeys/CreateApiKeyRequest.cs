using System.ComponentModel.DataAnnotations;

namespace SupportSphere.Application.DTOs.ApiKeys;

public class CreateApiKeyRequest
{
    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(250)]
    public string ScopesCsv { get; set; } = "tickets:read,tickets:write";

    public DateTime? ExpiresAtUtc { get; set; }
}
