using CleanupAll.Core.Models;

namespace CleanupAll.App.ViewModels;

public sealed class RamActionViewModel : ViewModelBase
{
    private ActionStatus _status = ActionStatus.Pending;
    private string _message = "Pending";
    private string _elapsed = "-";
    private string? _details;
    private bool _isIndeterminate;
    private double _progressValue;
    private bool _isActive;

    public required string Name { get; init; }
    public required int Step { get; init; }
    public required int Total { get; init; }
    public bool UsesUndocumentedApi { get; init; }
    public string StepLabel => $"{Step}/{Total}";

    public ActionStatus Status
    {
        get => _status;
        set
        {
            if (Set(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusDisplay));
            }
        }
    }

    public string StatusText => Status.ToString();
    public string StatusDisplay => Status switch
    {
        ActionStatus.Pending => "Pending",
        ActionStatus.Running => "Running",
        ActionStatus.Success => "Completed",
        ActionStatus.Failed => "Failed",
        ActionStatus.Skipped => "Skipped",
        ActionStatus.NeedsAdmin => "Administrator required",
        _ => Status.ToString()
    };

    public string Message { get => _message; set => Set(ref _message, value); }
    public string Elapsed { get => _elapsed; set => Set(ref _elapsed, value); }
    public string? Details { get => _details; set => Set(ref _details, value); }
    public bool IsIndeterminate { get => _isIndeterminate; set => Set(ref _isIndeterminate, value); }
    public double ProgressValue { get => _progressValue; set => Set(ref _progressValue, value); }
    public bool IsActive { get => _isActive; set => Set(ref _isActive, value); }

    public void Update(RamActionProgress p)
    {
        Status = p.Status;
        Details = p.Details;
        Message = BuildMessage(p);
        Elapsed = p.Elapsed == TimeSpan.Zero && p.Status == ActionStatus.Running ? "..." : $"{p.Elapsed.TotalSeconds:0.0}s";
        IsActive = p.Status == ActionStatus.Running;
        IsIndeterminate = p.Status == ActionStatus.Running;
        ProgressValue = p.Status switch
        {
            ActionStatus.Success or ActionStatus.Partial => 100,
            _ => 0
        };
    }

    public void Reset()
    {
        Status = ActionStatus.Pending;
        Message = "Pending - waiting to start.";
        Details = null;
        Elapsed = "-";
        IsIndeterminate = false;
        ProgressValue = 0;
        IsActive = false;
    }

    private static string BuildMessage(RamActionProgress p)
    {
        var baseMsg = string.IsNullOrWhiteSpace(p.Message) ? p.Status.ToString() : p.Message;
        var details = string.IsNullOrWhiteSpace(p.Details) ? "" : $" | Details: {p.Details}";
        return p.Status switch
        {
            ActionStatus.Pending => "Pending - waiting for previous action to finish.",
            ActionStatus.Running => $"Running now. {baseMsg}{details}",
            ActionStatus.Success => $"Completed successfully. Windows result: {baseMsg}{details}",
            ActionStatus.Failed => $"Failed. Windows result: {baseMsg}{details}",
            ActionStatus.Skipped => $"Skipped. Reason: {baseMsg}{details}",
            ActionStatus.NeedsAdmin => $"Administrator required. Windows result: {baseMsg}{details}",
            _ => $"{baseMsg}{details}"
        };
    }
}
