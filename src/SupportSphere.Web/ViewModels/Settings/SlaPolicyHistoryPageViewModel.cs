using SupportSphere.Application.DTOs.Analytics;

namespace SupportSphere.Web.ViewModels.Settings;

public class SlaPolicyHistoryPageViewModel
{
    public IReadOnlyList<SlaPolicyHistoryEntryViewModel> Entries { get; set; } = Array.Empty<SlaPolicyHistoryEntryViewModel>();
    public int LoadedCount { get; set; }
}

public class SlaPolicyHistoryEntryViewModel
{
    public DateTime OccurredAtUtc { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public SlaPolicySettingsDto Snapshot { get; set; } = new();
}
