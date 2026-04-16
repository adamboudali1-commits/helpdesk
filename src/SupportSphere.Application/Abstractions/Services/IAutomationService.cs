using SupportSphere.Application.DTOs.Automation;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Application.Abstractions.Services;

public interface IAutomationService
{
    Task EvaluateRulesAsync(Ticket ticket, RuleTriggerType trigger, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AutomationRuleDto>> GetRulesAsync(CancellationToken cancellationToken = default);
    Task<AutomationRuleDto?> GetRuleByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpsertRuleAsync(AutomationRuleDto dto, CancellationToken cancellationToken = default);
    Task SetRuleEnabledAsync(Guid id, bool isEnabled, CancellationToken cancellationToken = default);
    Task<Guid> DuplicateRuleAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteRuleAsync(Guid id, CancellationToken cancellationToken = default);
    Task ReorderRulesAsync(IReadOnlyList<Guid> orderedIds, CancellationToken cancellationToken = default);
}
