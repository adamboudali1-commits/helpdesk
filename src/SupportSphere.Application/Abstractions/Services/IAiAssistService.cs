using SupportSphere.Application.DTOs.Ai;

namespace SupportSphere.Application.Abstractions.Services;

public interface IAiAssistService
{
    Task<AiSuggestionDto> GenerateSuggestionAsync(string title, string description, CancellationToken cancellationToken = default);
    Task<string> BuildTicketSummaryAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetSuggestedCannedResponsesAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<string> ChatAsync(string prompt, IReadOnlyList<AiChatMessageDto>? history = null, CancellationToken cancellationToken = default);
}
