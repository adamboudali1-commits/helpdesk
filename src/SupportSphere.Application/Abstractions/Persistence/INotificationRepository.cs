using SupportSphere.Domain.Entities;

namespace SupportSphere.Application.Abstractions.Persistence;

public interface INotificationRepository : IRepository<Notification>
{
    Task<IReadOnlyList<Notification>> GetUnreadAsync(Guid userId, int take, CancellationToken cancellationToken = default);
}
