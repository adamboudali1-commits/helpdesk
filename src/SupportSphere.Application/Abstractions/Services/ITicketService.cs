using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Tickets;

namespace SupportSphere.Application.Abstractions.Services;

public interface ITicketService
{
    Task<TicketDto> CreateTicketAsync(CreateTicketRequest request, Guid customerId, string customerName, CancellationToken cancellationToken = default);
    Task<PagedResult<TicketDto>> GetTicketsAsync(TicketListFilter filter, CancellationToken cancellationToken = default);
    Task<TicketDto?> GetTicketByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TicketDto> AddTagAsync(Guid ticketId, string tagName, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task<TicketDto> RemoveTagAsync(Guid ticketId, string tagName, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task AssignTicketAsync(Guid ticketId, Guid agentId, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task UpdateStatusAsync(Guid ticketId, UpdateTicketStatusRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task UpdatePriorityAsync(Guid ticketId, UpdateTicketPriorityRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task UpdateCategoryAsync(Guid ticketId, UpdateTicketCategoryRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task MoveTicketAsync(Guid ticketId, MoveTicketRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default);
    Task AddCommentAsync(Guid ticketId, AddTicketCommentRequest request, Guid authorUserId, string authorName, CancellationToken cancellationToken = default);
    Task AddAttachmentAsync(Guid ticketId, AttachmentUploadRequest request, Guid uploaderUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> GetSimilarTicketsAsync(string title, string description, int take = 5, CancellationToken cancellationToken = default);
}
