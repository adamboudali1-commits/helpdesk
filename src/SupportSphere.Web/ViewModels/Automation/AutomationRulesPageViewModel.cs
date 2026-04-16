using SupportSphere.Application.DTOs.Automation;

namespace SupportSphere.Web.ViewModels.Automation;

public class AutomationRulesPageViewModel
{
    public IReadOnlyList<AutomationRuleDto> Rules { get; set; } = Array.Empty<AutomationRuleDto>();
    public AutomationRuleDto NewRule { get; set; } = new();
}
