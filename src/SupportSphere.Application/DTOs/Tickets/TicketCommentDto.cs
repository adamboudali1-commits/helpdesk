namespace SupportSphere.Application.DTOs.Tickets;

public class TicketCommentDto
{
    public Guid Id { get; set; }
    public string AuthorDisplayName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsInternal { get; set; }
    public DateTime CreatedDateUtc { get; set; }
}
