namespace SupportSphere.Infrastructure.Options;

public class BrevoEmailOptions
{
    public const string SectionName = "BrevoEmail";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.brevo.com";
    public string SenderEmail { get; set; } = string.Empty;
    public string SenderName { get; set; } = "SupportSphere";
}
