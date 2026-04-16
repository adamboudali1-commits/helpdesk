using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Web.ViewModels.Tickets;

public class TicketListPageViewModel
{
    public PagedResult<TicketDto> Tickets { get; set; } = new();
    public IReadOnlyList<CategoryOption> Categories { get; set; } = Array.Empty<CategoryOption>();
    public IReadOnlyList<string> AvailableTags { get; set; } = Array.Empty<string>();
    public TicketSidebarCounts SidebarCounts { get; set; } = new();
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Tag { get; set; }
    public int? Year { get; set; }
    public string Scope { get; set; } = "all-recent";
    public string? Query { get; set; }
}

public class TicketSidebarCounts
{
    public int AllRecent { get; set; }
    public int TicketsToHandle { get; set; }
    public int MyOpenTickets { get; set; }
    public int Undelivered { get; set; }
    public int MyTickets7Days { get; set; }
    public int Manage { get; set; }
    public int Open { get; set; }
    public int Pending { get; set; }
    public int OnHold { get; set; }
    public int Solved { get; set; }
    public int Closed { get; set; }
    public int Archive { get; set; }
    public int Spam { get; set; }
    public int Trash { get; set; }
}

public class CategoryOption
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
