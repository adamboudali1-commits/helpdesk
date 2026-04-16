using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.Abstractions.Persistence;

public interface IAutomationRuleRepository : IRepository<AutomationRule>
{
    Task<IReadOnlyList<AutomationRule>> GetEnabledByTriggerAsync(RuleTriggerType trigger, CancellationToken cancellationToken = default);
}
