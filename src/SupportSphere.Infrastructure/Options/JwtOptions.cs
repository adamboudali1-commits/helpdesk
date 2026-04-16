namespace SupportSphere.Infrastructure.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "SupportSphere";
    public string Audience { get; set; } = "SupportSphere.Api";
    public string SigningKey { get; set; } = "ChangeThisSigningKeyToA32CharsMinimum!";
    public int ExpiryMinutes { get; set; } = 120;
}
