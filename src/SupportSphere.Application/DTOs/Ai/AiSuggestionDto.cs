namespace SupportSphere.Application.DTOs.Ai;

public class AiSuggestionDto
{
    public string SuggestedCategory { get; set; } = string.Empty;
    public IReadOnlyList<string> SuggestedTags { get; set; } = Array.Empty<string>();
    public string Summary { get; set; } = string.Empty;
    public IReadOnlyList<Guid> SimilarTicketIds { get; set; } = Array.Empty<Guid>();
    public IReadOnlyList<string> CannedResponses { get; set; } = Array.Empty<string>();
}
