namespace SupportSphere.Application.DTOs.ApiKeys;

public class ApiKeyDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ScopesCsv { get; set; } = string.Empty;
    public DateTime? ExpiresAtUtc { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
