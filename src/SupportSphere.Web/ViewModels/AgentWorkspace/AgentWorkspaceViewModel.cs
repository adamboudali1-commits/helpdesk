using SupportSphere.Application.DTOs.Tickets;

namespace SupportSphere.Web.ViewModels.AgentWorkspace;

public class AgentWorkspaceViewModel
{
    public IReadOnlyList<TicketDto> Open { get; set; } = Array.Empty<TicketDto>();
    public IReadOnlyList<TicketDto> Pending { get; set; } = Array.Empty<TicketDto>();
    public IReadOnlyList<TicketDto> Resolved { get; set; } = Array.Empty<TicketDto>();
    public IReadOnlyList<TicketDto> Closed { get; set; } = Array.Empty<TicketDto>();
    public IReadOnlyList<string> QuickReplies { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Macros { get; set; } = Array.Empty<string>();
    public string CurrentStatus { get; set; } = "Disponible";
}
