using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.DTOs.Tickets;

public class TicketListFilter
{
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public Guid? AssignedAgentId { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Tag { get; set; }
    public string? Scope { get; set; }
    public string? Query { get; set; }
    public int? Year { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
