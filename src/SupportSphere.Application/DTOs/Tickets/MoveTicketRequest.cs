namespace SupportSphere.Application.DTOs.Tickets;

public class MoveTicketRequest
{
    // Allowed values: archive, spam, trash, inbox
    public string Destination { get; set; } = string.Empty;
}
