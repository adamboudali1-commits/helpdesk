using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Domain.Entities;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Repositories;

public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(SupportSphereDbContext context)
        : base(context)
    {
    }

    public async Task<IReadOnlyList<Notification>> GetUnreadAsync(Guid userId, int take, CancellationToken cancellationToken = default)
    {
        return await Context.Notifications
            .AsNoTracking()
            .Where(x => x.RecipientUserId == userId && !x.IsRead)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);
    }
}
