namespace SupportSphere.Infrastructure.Options;

public class GoogleAiOptions
{
    public const string SectionName = "GoogleAi";

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-flash-latest";
    public string SystemPrompt { get; set; } = "You are SupportSphere Assistant. Provide concise, practical support operations guidance and draft Customer-safe responses.";
}
