using SupportSphere.Application.DTOs.Notifications;
using SupportSphere.Domain.Entities;

namespace SupportSphere.Application.Abstractions.Services;

public interface INotificationService
{
    Task NotifyTicketUpdateAsync(Ticket ticket, string message, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NotificationDto>> GetUnreadAsync(Guid userId, int take = 10, CancellationToken cancellationToken = default);
    Task MarkAsReadAsync(Guid notificationId, Guid userId, CancellationToken cancellationToken = default);
}

