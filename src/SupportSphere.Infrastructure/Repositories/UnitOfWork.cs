using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly SupportSphereDbContext _context;

    public UnitOfWork(
        SupportSphereDbContext context,
        ITicketRepository tickets,
        IKnowledgeBaseRepository knowledgeBase,
        IAutomationRuleRepository automationRules,
        INotificationRepository notifications,
        IActivityLogRepository activityLogs)
    {
        _context = context;
        Tickets = tickets;
        KnowledgeBase = knowledgeBase;
        AutomationRules = automationRules;
        Notifications = notifications;
        ActivityLogs = activityLogs;
    }

    public ITicketRepository Tickets { get; }
    public IKnowledgeBaseRepository KnowledgeBase { get; }
    public IAutomationRuleRepository AutomationRules { get; }
    public INotificationRepository Notifications { get; }
    public IActivityLogRepository ActivityLogs { get; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }
}
