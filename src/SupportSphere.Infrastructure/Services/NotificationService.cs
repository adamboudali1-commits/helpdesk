using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Notifications;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly SupportSphereDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IUnitOfWork unitOfWork,
        SupportSphereDbContext context,
        IEmailSender emailSender,
        ILogger<NotificationService> logger)
    {
        _unitOfWork = unitOfWork;
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task NotifyTicketUpdateAsync(Ticket ticket, string message, CancellationToken cancellationToken = default)
    {
        var recipients = new HashSet<Guid> { ticket.CustomerId };
        if (ticket.AssignedAgentId.HasValue)
        {
            recipients.Add(ticket.AssignedAgentId.Value);
        }

        foreach (var recipientId in recipients)
        {
            await _unitOfWork.Notifications.AddAsync(new Notification
            {
                RecipientUserId = recipientId,
                Title = $"Ticket {ticket.TicketNumber} update",
                Body = message,
                Url = $"/Tickets/Details/{ticket.Id}",
                Channel = NotificationChannel.InApp,
                IsRead = false,
                CreatedAtUtc = DateTime.UtcNow
            }, cancellationToken);

            var recipient = await _context.Users.FirstOrDefaultAsync(x => x.Id == recipientId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(recipient?.Email))
            {
                await _emailSender.SendEmailAsync(
                    recipient.Email,
                    $"SupportSphere ticket update {ticket.TicketNumber}",
                    $"<p>{message}</p><p><a href=\"/Tickets/Details/{ticket.Id}\">View ticket</a></p>",
                    cancellationToken);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Notifications generated for ticket {TicketId}", ticket.Id);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUnreadAsync(Guid userId, int take = 10, CancellationToken cancellationToken = default)
    {
        var notifications = await _unitOfWork.Notifications.GetUnreadAsync(userId, take, cancellationToken);
        return notifications
            .Select(x => new NotificationDto
            {
                Id = x.Id,
                Title = x.Title,
                Body = x.Body,
                Url = x.Url,
                Channel = x.Channel,
                IsRead = x.IsRead,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .ToList();
    }

    public async Task MarkAsReadAsync(Guid notificationId, Guid userId, CancellationToken cancellationToken = default)
    {
        var notification = await _unitOfWork.Notifications.GetByIdAsync(notificationId, cancellationToken);
        if (notification == null || notification.RecipientUserId != userId)
        {
            return;
        }

        notification.IsRead = true;
        notification.ReadAtUtc = DateTime.UtcNow;
        _unitOfWork.Notifications.Update(notification);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
