using Microsoft.EntityFrameworkCore;
using System.Data;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Repositories;

public class TicketRepository : GenericRepository<Ticket>, ITicketRepository
{
    public TicketRepository(SupportSphereDbContext context)
        : base(context)
    {
    }

    public async Task<Ticket?> GetTicketWithDetailsAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        return await Context.Tickets
            .Include(x => x.Category)
            .Include(x => x.Comments.OrderBy(c => c.CreatedDateUtc))
            .Include(x => x.Attachments)
            .Include(x => x.History.OrderByDescending(h => h.OccurredAtUtc))
            .Include(x => x.TicketTags)
                .ThenInclude(x => x.Tag)
            .FirstOrDefaultAsync(x => x.Id == ticketId, cancellationToken);
    }

    public async Task<PagedResult<Ticket>> GetFilteredAsync(TicketListFilter filter, CancellationToken cancellationToken = default)
    {
        IQueryable<Ticket> query = Context.Tickets
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.TicketTags)
                .ThenInclude(x => x.Tag);

        var scope = string.IsNullOrWhiteSpace(filter.Scope)
            ? "all-recent"
            : filter.Scope.Trim().ToLowerInvariant();

        query = scope switch
        {
            "archive" => query.Where(x => x.IsArchived && !x.IsSpam && !x.IsDeleted),
            "spam" => query.Where(x => x.IsSpam && !x.IsDeleted),
            "trash" => query.Where(x => x.IsDeleted),
            "undelivered" => query.Where(x => !x.IsDeleted && !x.IsSpam && !x.IsArchived
                && !x.AssignedAgentId.HasValue
                && (x.Status == TicketStatus.Open || x.Status == TicketStatus.Pending || x.Status == TicketStatus.OnHold)),
            "tickets-to-handle" => query.Where(x => !x.IsDeleted && !x.IsSpam && !x.IsArchived
                && (x.Status == TicketStatus.Open || x.Status == TicketStatus.Pending || x.Status == TicketStatus.OnHold)),
            "my-tickets-7" => query.Where(x => !x.IsDeleted && !x.IsSpam && !x.IsArchived
                && x.CustomerId == (filter.CustomerId ?? Guid.Empty)
                && x.CreatedDateUtc >= DateTime.UtcNow.AddDays(-7)),
            "manage" => query.Where(x => !x.IsDeleted && !x.IsSpam && !x.IsArchived),
            "my-open" => query.Where(x => !x.IsDeleted && !x.IsSpam && !x.IsArchived
                && x.AssignedAgentId.HasValue
                && x.AssignedAgentId == filter.AssignedAgentId
                && (x.Status == TicketStatus.Open || x.Status == TicketStatus.Pending || x.Status == TicketStatus.OnHold)),
            _ => query.Where(x => !x.IsDeleted && !x.IsSpam && !x.IsArchived)
        };

        if (filter.Status.HasValue)
        {
            query = query.Where(x => x.Status == filter.Status.Value);
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(x => x.Priority == filter.Priority.Value);
        }

        if (filter.Year.HasValue)
        {
            query = query.Where(x => x.CreatedDateUtc.Year == filter.Year.Value);
        }

        if (filter.AssignedAgentId.HasValue)
        {
            query = query.Where(x => x.AssignedAgentId == filter.AssignedAgentId.Value);
        }

        if (filter.CustomerId.HasValue)
        {
            query = query.Where(x => x.CustomerId == filter.CustomerId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var normalizedTag = filter.Tag.Trim().ToLowerInvariant();
            query = query.Where(x => x.TicketTags.Any(tt => tt.Tag != null && tt.Tag.Name == normalizedTag));
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var q = filter.Query.Trim();
            query = query.Where(x => x.Title.Contains(q) || x.Description.Contains(q) || x.TicketNumber.Contains(q));
        }

        var total = await query.CountAsync(cancellationToken);
        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = filter.PageSize is < 1 or > 100 ? 20 : filter.PageSize;

        var items = await query
            .OrderByDescending(x => x.CreatedDateUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Ticket>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<long> GetNextGlobalTicketNumberAsync(CancellationToken cancellationToken = default)
    {
        if (Context.Database.IsSqlServer())
        {
            return await GetNextSequenceValueAsync(cancellationToken);
        }

        var count = await Context.Tickets.LongCountAsync(cancellationToken);
        return count + 1;
    }

    public async Task<Tag?> FindTagByNameAsync(string tagName, CancellationToken cancellationToken = default)
    {
        var normalizedTag = tagName.Trim().ToLowerInvariant();
        return await Context.Tags.FirstOrDefaultAsync(x => x.Name == normalizedTag, cancellationToken);
    }

    private async Task<long> GetNextSequenceValueAsync(CancellationToken cancellationToken)
    {
        var connection = Context.Database.GetDbConnection();
        var shouldCloseConnection = connection.State != ConnectionState.Open;

        if (shouldCloseConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT NEXT VALUE FOR [dbo].[TicketNumberSequence]";
            var result = await command.ExecuteScalarAsync(cancellationToken)
                ?? throw new InvalidOperationException("Failed to get next ticket sequence value.");

            return Convert.ToInt64(result);
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await connection.CloseAsync();
            }
        }
    }

    public async Task<IReadOnlyList<Ticket>> GetSimilarAsync(string title, string description, int take, CancellationToken cancellationToken = default)
    {
        var titleToken = title.Length > 20 ? title[..20] : title;
        var descriptionToken = description.Length > 30 ? description[..30] : description;
        return await Context.Tickets
            .AsNoTracking()
            .Where(x => x.Title.Contains(titleToken) || x.Description.Contains(descriptionToken))
            .OrderByDescending(x => x.UpdatedDateUtc ?? x.CreatedDateUtc)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountByStatusAsync(TicketStatus status, CancellationToken cancellationToken = default)
    {
        return await Context.Tickets.CountAsync(x => x.Status == status, cancellationToken);
    }

    public async Task<int> CountSlaBreachesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await Context.Tickets.CountAsync(
            x => (x.Status == TicketStatus.Open || x.Status == TicketStatus.Pending)
                && x.SlaDeadlineUtc.HasValue
                && x.SlaDeadlineUtc.Value < now,
            cancellationToken);
    }
}
