using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.Abstractions.Persistence;

public interface ITicketRepository : IRepository<Ticket>
{
    Task<Ticket?> GetTicketWithDetailsAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<PagedResult<Ticket>> GetFilteredAsync(TicketListFilter filter, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Ticket>> GetSimilarAsync(string title, string description, int take, CancellationToken cancellationToken = default);
    Task<long> GetNextGlobalTicketNumberAsync(CancellationToken cancellationToken = default);
    Task<Tag?> FindTagByNameAsync(string tagName, CancellationToken cancellationToken = default);
    Task<int> CountByStatusAsync(TicketStatus status, CancellationToken cancellationToken = default);
    Task<int> CountSlaBreachesAsync(CancellationToken cancellationToken = default);
}
