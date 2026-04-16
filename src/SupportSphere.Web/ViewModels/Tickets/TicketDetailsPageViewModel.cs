using SupportSphere.Application.DTOs.Tickets;

namespace SupportSphere.Web.ViewModels.Tickets;

public class TicketDetailsPageViewModel
{
    public TicketDto Ticket { get; set; } = new();
    public string AiSummary { get; set; } = string.Empty;
    public IReadOnlyList<string> SuggestedResponses { get; set; } = Array.Empty<string>();
    public IReadOnlyList<AgentOption> Agents { get; set; } = Array.Empty<AgentOption>();
    public IReadOnlyList<CategoryOption> Categories { get; set; } = Array.Empty<CategoryOption>();
    public bool CanSubmitCsat { get; set; }
    public int? CurrentCsatScore { get; set; }
    public string? CurrentCsatComment { get; set; }
}

public class AgentOption
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
