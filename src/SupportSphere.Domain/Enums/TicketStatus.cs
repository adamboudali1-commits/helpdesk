namespace SupportSphere.Domain.Enums;

public enum TicketStatus
{
    Open = 1,
    Pending = 2,
    Solved = 3,
    Resolved = Solved,
    Closed = 4,
    OnHold = 5,
    Draft = 6
}
