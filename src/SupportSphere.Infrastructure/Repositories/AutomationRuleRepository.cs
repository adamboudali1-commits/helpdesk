using Microsoft.EntityFrameworkCore;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Repositories;

public class AutomationRuleRepository : GenericRepository<AutomationRule>, IAutomationRuleRepository
{
    public AutomationRuleRepository(SupportSphereDbContext context)
        : base(context)
    {
    }

    public async Task<IReadOnlyList<AutomationRule>> GetEnabledByTriggerAsync(RuleTriggerType trigger, CancellationToken cancellationToken = default)
    {
        return await Context.AutomationRules
            .Where(x => x.IsEnabled && x.Trigger == trigger)
            .OrderBy(x => x.PriorityOrder)
            .ToListAsync(cancellationToken);
    }
}
