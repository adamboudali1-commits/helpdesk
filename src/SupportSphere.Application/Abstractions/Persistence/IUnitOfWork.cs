namespace SupportSphere.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    ITicketRepository Tickets { get; }
    IKnowledgeBaseRepository KnowledgeBase { get; }
    IAutomationRuleRepository AutomationRules { get; }
    INotificationRepository Notifications { get; }
    IActivityLogRepository ActivityLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
