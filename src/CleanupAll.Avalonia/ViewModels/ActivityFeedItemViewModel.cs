namespace CleanupAll.App.ViewModels;

public sealed class ActivityFeedItemViewModel
{
    public required string Time { get; init; }
    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required CleanupAll.Core.Models.ActionStatus Status { get; init; }
    public string StatusLabel => Status switch
    {
        CleanupAll.Core.Models.ActionStatus.Success => "Success",
        CleanupAll.Core.Models.ActionStatus.Partial => "Partial",
        CleanupAll.Core.Models.ActionStatus.Running => "Running",
        CleanupAll.Core.Models.ActionStatus.Failed => "Failed",
        CleanupAll.Core.Models.ActionStatus.NeedsAdmin => "Needs Admin",
        CleanupAll.Core.Models.ActionStatus.Skipped => "Skipped",
        CleanupAll.Core.Models.ActionStatus.Pending => "Info",
        _ => Status.ToString()
    };
}
