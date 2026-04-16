namespace SupportSphere.Infrastructure.Options;

public class GroqAiOptions
{
    public const string SectionName = "GroqAi";

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "llama-3.1-8b-instant";
    public string SystemPrompt { get; set; } = "You are SupportSphere Assistant. Provide concise, practical support operations guidance and draft Customer-safe responses.";
}
