using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using CleanupAll.Core.Models;
using CleanupAll.Core.Services;

namespace CleanupAll.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly IRamCleanupService _ram;
    private readonly IDriveCleanupService _drives;
    private readonly IElevationService _elevation;
    private readonly IAppLogger _log;

    private bool _isBusy;
    private string _statusText = "Ready.";
    private string _currentOperation = "Idle";
    private string _activityTitle = "Ready";
    private string _activitySubtitle = "No operation is running.";
    private bool _isSpinnerVisible;
    private double _progress;
    private bool _isProgressIndeterminate;
    private double _diskProgress;
    private bool _diskIsProgressIndeterminate;
    private string _diskCurrentOperation = "Idle";
    private string _elapsed = "00:00";
    private string _driveSummary = "";
    private string _cleanupReport = "";
    private string _ramReport = "";
    private string _diskReport = "";
    private string _totalRecoverable = "0 B";
    private string _liveActivity = "Ready.";
    private string _ramLiveActivity = "Ready.";
    private string _diskLiveActivity = "Ready.";
    private string _scanDriveProgressText = "0/0 drives scanned";
    private string _scanLocationText = "";
    private int _scanCandidatesFound;
    private int _scanDrivesScanned;
    private int _scanDrivesTotal;
    private int _cleanupCompleted;
    private int _cleanupTotal;
    private long _cleanupBytesReclaimed;
    private string _cleanupCurrentItem = "";
    private string _cleanupCurrentCategory = "";
    private int _selectedViewIndex;
    private string _ramGaugeCenter = "0/5";
    private string _ramGaugeSub = "Actions performed";
    private string _diskGaugeCenter = "0%";
    private string _diskGaugeSub = "Scan progress";
    private double _diskGaugeValue;
    private string _lastRamSummary = "No RAM cleanup run yet.";
    private string _lastDiskSummary = "No disk scan run yet.";
    private int _ramSuccessCount;
    private int _ramPartialCount;
    private int _ramNeedsAdminCount;
    private int _ramFailedCount;
    private int _ramSkippedCount;
    private CancellationTokenSource? _cts;
    private readonly Stopwatch _opSw = new();
    private readonly System.Windows.Threading.DispatcherTimer _timer;

    public MainViewModel(IRamCleanupService ram, IDriveCleanupService drives, IElevationService elevation, IAppLogger log)
    {
        _ram = ram;
        _drives = drives;
        _elevation = elevation;
        _log = log;

        RamActions = new ObservableCollection<RamActionViewModel>(_ram.GetActions().Select((a, i) => new RamActionViewModel
        {
            Name = a.Name,
            Step = i + 1,
            Total = 5,
            UsesUndocumentedApi = a.UsesUndocumentedApi,
            Message = a.Description
        }));
        ScanResults = new ObservableCollection<DriveScanResultViewModel>();
        Candidates = new ObservableCollection<CleanupCandidateViewModel>();
        CandidatesView = CollectionViewSource.GetDefaultView(Candidates);
        CandidatesView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CleanupCandidateViewModel.DriveRoot)));
        CandidatesView.SortDescriptions.Add(new SortDescription(nameof(CleanupCandidateViewModel.DriveRoot), ListSortDirection.Ascending));
        CandidatesView.SortDescriptions.Add(new SortDescription(nameof(CleanupCandidateViewModel.Category), ListSortDirection.Ascending));
        CandidatesView.SortDescriptions.Add(new SortDescription(nameof(CleanupCandidateViewModel.SizeBytes), ListSortDirection.Descending));

        CleanRamCommand = new RelayCommand(() => _ = RunRamCleanupAsync(), () => !IsBusy);
        CleanAllDisksCommand = new RelayCommand(() => _ = ScanAndPrepareCleanupAsync(), () => !IsBusy);
        ExecuteCleanupCommand = new RelayCommand(() => _ = ExecuteCleanupAsync(), () => !IsBusy && Candidates.Any(c => c.IsSelected && !c.IsProtected));
        CancelCommand = new RelayCommand(Cancel, () => IsBusy);
        RefreshDrivesCommand = new RelayCommand(RefreshDrives, () => !IsBusy);
        RunAsAdminCommand = new RelayCommand(RequestAdminRestart, () => !IsBusy && !_elevation.IsElevated);
        SelectAllCommand = new RelayCommand(() => SetSelection(true), () => !IsBusy && Candidates.Any(c => !c.IsProtected));
        SelectNoneCommand = new RelayCommand(() => SetSelection(false), () => !IsBusy && Candidates.Any());

        _timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => { if (_opSw.IsRunning) Elapsed = _opSw.Elapsed.ToString(@"mm\:ss"); };
        ActivityFeed = new ObservableCollection<ActivityFeedItemViewModel>();
        ActivityTitle = "Ready";
        ActivitySubtitle = "No operation is running.";
        IsSpinnerVisible = false;
        AddActivity("Ready", "Cleanup All is ready.", ActionStatus.Pending);
        RefreshDrives();
        UpdateRamDashboard();
        UpdateDiskDashboard();
    }

    public ObservableCollection<RamActionViewModel> RamActions { get; }
    public ObservableCollection<DriveScanResultViewModel> ScanResults { get; }
    public ObservableCollection<CleanupCandidateViewModel> Candidates { get; }
    public ICollectionView CandidatesView { get; }
    public ObservableCollection<ActivityFeedItemViewModel> ActivityFeed { get; }

    public RelayCommand CleanRamCommand { get; }
    public RelayCommand CleanAllDisksCommand { get; }
    public RelayCommand ExecuteCleanupCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand RefreshDrivesCommand { get; }
    public RelayCommand RunAsAdminCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand SelectNoneCommand { get; }

    public int SelectedViewIndex { get => _selectedViewIndex; set => Set(ref _selectedViewIndex, value); }
    public double RamGaugeValue => RamActions.Count == 0 ? 0 : RamActions.Count(a => a.Status is ActionStatus.Success or ActionStatus.Partial) * 100.0 / RamActions.Count;
    public string RamGaugeCenter { get => _ramGaugeCenter; private set => Set(ref _ramGaugeCenter, value); }
    public string RamGaugeSub { get => _ramGaugeSub; private set => Set(ref _ramGaugeSub, value); }
    public double DiskGaugeValue { get => _diskGaugeValue; private set => Set(ref _diskGaugeValue, value); }
    public string DiskGaugeCenter { get => _diskGaugeCenter; private set => Set(ref _diskGaugeCenter, value); }
    public string DiskGaugeSub { get => _diskGaugeSub; private set => Set(ref _diskGaugeSub, value); }
    public string LastRamSummary { get => _lastRamSummary; private set => Set(ref _lastRamSummary, value); }
    public string LastDiskSummary { get => _lastDiskSummary; private set => Set(ref _lastDiskSummary, value); }
    public int RamSuccessCount { get => _ramSuccessCount; private set => Set(ref _ramSuccessCount, value); }
    public int RamPartialCount { get => _ramPartialCount; private set => Set(ref _ramPartialCount, value); }
    public int RamNeedsAdminCount { get => _ramNeedsAdminCount; private set => Set(ref _ramNeedsAdminCount, value); }
    public int RamFailedCount { get => _ramFailedCount; private set => Set(ref _ramFailedCount, value); }
    public int RamSkippedCount { get => _ramSkippedCount; private set => Set(ref _ramSkippedCount, value); }
    public string DiskCandidatesSummary => $"{Candidates.Count} candidates";
    public string DiskDrivesScannedSummary => ScanDriveProgressText;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
            {
                RaiseCommands();
                OnPropertyChanged(nameof(IsSpinnerVisible));
            }
        }
    }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string CurrentOperation { get => _currentOperation; private set => Set(ref _currentOperation, value); }
    public string ActivityTitle { get => _activityTitle; private set => Set(ref _activityTitle, value); }
    public string ActivitySubtitle { get => _activitySubtitle; private set => Set(ref _activitySubtitle, value); }
    public bool IsSpinnerVisible { get => _isSpinnerVisible; private set => Set(ref _isSpinnerVisible, value); }
    public double Progress { get => _progress; private set => Set(ref _progress, value); }
    public bool IsProgressIndeterminate { get => _isProgressIndeterminate; private set => Set(ref _isProgressIndeterminate, value); }
    public double DiskProgress { get => _diskProgress; private set => Set(ref _diskProgress, value); }
    public bool DiskIsProgressIndeterminate { get => _diskIsProgressIndeterminate; private set => Set(ref _diskIsProgressIndeterminate, value); }
    public string DiskCurrentOperation { get => _diskCurrentOperation; private set => Set(ref _diskCurrentOperation, value); }
    public string Elapsed { get => _elapsed; private set => Set(ref _elapsed, value); }
    public string DriveSummary { get => _driveSummary; private set => Set(ref _driveSummary, value); }
    public string CleanupReport { get => _cleanupReport; private set => Set(ref _cleanupReport, value); }
    public string RamReport { get => _ramReport; private set => Set(ref _ramReport, value); }
    public string DiskReport { get => _diskReport; private set => Set(ref _diskReport, value); }
    public string TotalRecoverable { get => _totalRecoverable; private set => Set(ref _totalRecoverable, value); }
    public string LiveActivity { get => _liveActivity; private set => Set(ref _liveActivity, value); }
    public string RamLiveActivity { get => _ramLiveActivity; private set => Set(ref _ramLiveActivity, value); }
    public string DiskLiveActivity { get => _diskLiveActivity; private set => Set(ref _diskLiveActivity, value); }
    public string ScanDriveProgressText { get => _scanDriveProgressText; private set => Set(ref _scanDriveProgressText, value); }
    public string ScanLocationText { get => _scanLocationText; private set => Set(ref _scanLocationText, value); }
    public int ScanCandidatesFound { get => _scanCandidatesFound; private set => Set(ref _scanCandidatesFound, value); }
    public int ScanDrivesScanned { get => _scanDrivesScanned; private set => Set(ref _scanDrivesScanned, value); }
    public int ScanDrivesTotal { get => _scanDrivesTotal; private set => Set(ref _scanDrivesTotal, value); }
    public int CleanupCompleted { get => _cleanupCompleted; private set => Set(ref _cleanupCompleted, value); }
    public int CleanupTotal { get => _cleanupTotal; private set => Set(ref _cleanupTotal, value); }
    public long CleanupBytesReclaimed { get => _cleanupBytesReclaimed; private set { if (Set(ref _cleanupBytesReclaimed, value)) OnPropertyChanged(nameof(CleanupBytesReclaimedDisplay)); } }
    public string CleanupBytesReclaimedDisplay => CleanupCandidate.FormatBytes(CleanupBytesReclaimed);
    public string CleanupCurrentItem { get => _cleanupCurrentItem; private set => Set(ref _cleanupCurrentItem, value); }
    public string CleanupCurrentCategory { get => _cleanupCurrentCategory; private set => Set(ref _cleanupCurrentCategory, value); }
    public bool IsElevated => _elevation.IsElevated;
    public string ElevationStatus => IsElevated ? "Administrator: Yes" : "Administrator: No (normal mode)";

    public string RamWarning =>
        "RAM cleanup may cause temporary slowdowns because Windows may reload data from disk. " +
        "It does not delete personal files and does not guarantee better performance. " +
        "Actions 3-5 use undocumented Windows internal memory commands and are reported honestly if unsupported or denied.";

    public string DiskWarning =>
        "Disk cleanup scans for safe, clearly identified unnecessary files. Hidden items are inspected but not assumed safe. " +
        "Protected/system/personal files are never silently deleted. Locked or permission-restricted files are skipped and reported.";

    private void RaiseCommands()
    {
        CleanRamCommand.RaiseCanExecuteChanged();
        CleanAllDisksCommand.RaiseCanExecuteChanged();
        ExecuteCleanupCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        RefreshDrivesCommand.RaiseCanExecuteChanged();
        RunAsAdminCommand.RaiseCanExecuteChanged();
        SelectAllCommand.RaiseCanExecuteChanged();
        SelectNoneCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsElevated));
        OnPropertyChanged(nameof(ElevationStatus));
    }

    private void AddActivity(string title, string detail, ActionStatus status)
    {
        var item = new ActivityFeedItemViewModel
        {
            Time = DateTime.Now.ToString("HH:mm:ss"),
            Title = title,
            Detail = detail,
            Status = status
        };
        void add()
        {
            ActivityFeed.Insert(0, item);
            while (ActivityFeed.Count > 60) ActivityFeed.RemoveAt(ActivityFeed.Count - 1);
        }
        if (System.Windows.Application.Current?.Dispatcher?.CheckAccess() == false)
            System.Windows.Application.Current.Dispatcher.Invoke(add);
        else add();
    }

    private void UpdateRamDashboard()
    {
        var performed = RamActions.Count(a => a.Status is ActionStatus.Success or ActionStatus.Partial);
        RamSuccessCount = RamActions.Count(a => a.Status == ActionStatus.Success);
        RamPartialCount = RamActions.Count(a => a.Status == ActionStatus.Partial);
        RamNeedsAdminCount = RamActions.Count(a => a.Status == ActionStatus.NeedsAdmin);
        RamFailedCount = RamActions.Count(a => a.Status == ActionStatus.Failed);
        RamSkippedCount = RamActions.Count(a => a.Status == ActionStatus.Skipped);
        RamGaugeCenter = $"{performed}/{Math.Max(1, RamActions.Count)}";
        RamGaugeSub = RamNeedsAdminCount > 0 && performed == 0 ? "Needs Admin" : "Actions performed";
        OnPropertyChanged(nameof(RamGaugeValue));
    }

    private void UpdateDiskDashboard()
    {
        var selected = Candidates.Where(c => c.IsSelected && !c.IsProtected).ToList();
        TotalRecoverable = CleanupCandidate.FormatBytes(selected.Sum(c => c.SizeBytes));
        OnPropertyChanged(nameof(DiskCandidatesSummary));
        OnPropertyChanged(nameof(DiskDrivesScannedSummary));
        // Disk gauge: show scan/cleanup progress when busy/active; otherwise show selected vs candidates as informational (not reclaimed).
        if (IsBusy)
        {
            DiskGaugeValue = Math.Clamp(DiskProgress, 0, 100);
            DiskGaugeCenter = $"{DiskGaugeValue:0}%";
            DiskGaugeSub = DiskCurrentOperation.Contains("Scan", StringComparison.OrdinalIgnoreCase) ? "Scan progress" : "Cleanup progress";
        }
        else if (Candidates.Count > 0)
        {
            var pct = selected.Count * 100.0 / Candidates.Count;
            DiskGaugeValue = pct;
            DiskGaugeCenter = selected.Count.ToString();
            DiskGaugeSub = "Selected safe";
        }
        else
        {
            DiskGaugeValue = 0;
            DiskGaugeCenter = "0";
            DiskGaugeSub = "Candidates";
        }
    }

    private void RefreshDrives()
    {
        try
        {
            var drives = _drives.GetDrives();
            DriveSummary = string.Join(Environment.NewLine, drives.Select(d =>
            {
                var size = d.IsReady && d.TotalBytes.HasValue && d.FreeBytes.HasValue
                    ? $"{FormatBytes(d.FreeBytes.Value)} free / {FormatBytes(d.TotalBytes.Value)} total"
                    : (d.StatusMessage ?? "Unavailable");
                var label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? d.DriveLetter : $"{d.DriveLetter} ({d.VolumeLabel})";
                return $"{label} - {d.DriveType} - {size}{(d.IsSystemDrive ? " [System]" : "")}";
            }));
            StatusText = $"Detected {drives.Count} drive(s).";
            if (!IsBusy)
            {
                ActivityTitle = "Ready";
                ActivitySubtitle = StatusText;
                DiskLiveActivity = StatusText;
                LiveActivity = StatusText;
            }
        }
        catch (Exception ex)
        {
            DriveSummary = "Could not detect drives: " + ex.Message;
            _log.Error("RefreshDrives failed", ex);
            StatusText = DriveSummary;
            if (!IsBusy)
            {
                ActivityTitle = "Ready";
                ActivitySubtitle = DriveSummary;
                DiskLiveActivity = DriveSummary;
                LiveActivity = DriveSummary;
            }
        }
    }

    private async Task RunRamCleanupAsync()
    {
        if (IsBusy) return;
        var confirm = MessageBox.Show(
            "Clean RAM will run 5 actions in order.\n\n" +
            "1. Empty Working Sets\n2. Empty System Working Set\n3. Empty Modified Page List\n4. Empty Standby List\n5. Empty Priority 0 Standby List\n\n" +
            RamWarning + "\n\nContinue?",
            "Confirm Clean RAM", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        IsBusy = true;
        IsSpinnerVisible = true;
        _cts = new CancellationTokenSource();
        _opSw.Restart(); _timer.Start();
        CurrentOperation = "Cleaning RAM...";
        ActivityTitle = "Cleaning RAM...";
        ActivitySubtitle = "Preparing RAM cleanup...";
        Progress = 0;
        IsProgressIndeterminate = false;
        RamReport = ""; CleanupReport = "";
        RamLiveActivity = "Preparing RAM cleanup...";
        LiveActivity = RamLiveActivity;
        StatusText = "Preparing RAM cleanup...";
        foreach (var a in RamActions) a.Reset();

        try
        {
            var progress = new Progress<RamActionProgress>(p =>
            {
                var vm = RamActions.FirstOrDefault(x => x.Step == p.Step);
                vm?.Update(p);

                var running = RamActions.FirstOrDefault(x => x.Status == ActionStatus.Running);
                if (running is not null)
                {
                    ActivityTitle = "Cleaning RAM...";
                    ActivitySubtitle = $"Running action {running.Step} of {running.Total}: {running.Name}";
                    CurrentOperation = ActivitySubtitle;
                    StatusText = ActivitySubtitle;
                    RamLiveActivity = $"{ActivitySubtitle}. {running.Message}"; LiveActivity = RamLiveActivity;
                }
                else
                {
                    var latest = RamActions.FirstOrDefault(x => x.Step == p.Step);
                    ActivityTitle = "Cleaning RAM...";
                    ActivitySubtitle = $"Completed action {p.Step} of {p.TotalSteps}: {p.Name} - {latest?.StatusDisplay ?? p.Status.ToString()}";
                    CurrentOperation = "Cleaning RAM...";
                    StatusText = ActivitySubtitle;
                    RamLiveActivity = $"{p.Name}: {latest?.StatusDisplay ?? p.Status.ToString()}. {latest?.Message}"; LiveActivity = RamLiveActivity;
                }

                var completed = RamActions.Count(x => x.Status is ActionStatus.Success or ActionStatus.Failed or ActionStatus.Skipped or ActionStatus.NeedsAdmin);
                Progress = completed * 100.0 / Math.Max(1, RamActions.Count);
                IsProgressIndeterminate = false;
            });

            var report = await _ram.RunAllAsync(progress, _cts.Token);
            foreach (var a in report.Actions)
            {
                var vm = RamActions.FirstOrDefault(x => x.Step == a.Step);
                vm?.Update(a);
            }

            var successCount = report.Actions.Count(a => a.Status == ActionStatus.Success);
            var partialCount = report.Actions.Count(a => a.Status == ActionStatus.Partial);
            var failedCount = report.Actions.Count(a => a.Status == ActionStatus.Failed);
            var needsAdminCount = report.Actions.Count(a => a.Status == ActionStatus.NeedsAdmin);
            var skippedCount = report.Actions.Count(a => a.Status == ActionStatus.Skipped);
            var performedCount = successCount + partialCount;

            Progress = performedCount * 100.0 / Math.Max(1, RamActions.Count);
            IsProgressIndeterminate = false;
            RamReport = BuildRamReport(report); CleanupReport = RamReport;

            var summary = $"Completed: {successCount}, " +
                          $"Partial: {partialCount}, " +
                          $"Failed: {failedCount}, " +
                          $"Administrator required: {needsAdminCount}, " +
                          $"Skipped: {skippedCount}, " +
                          $"Cancelled: {report.Cancelled}";
            if (report.Cancelled)
            {
                StatusText = "RAM cleanup cancelled.";
                ActivityTitle = "RAM cleanup cancelled";
                ActivitySubtitle = summary;
                RamLiveActivity = $"RAM cleanup cancelled. {summary}"; LiveActivity = RamLiveActivity;
            }
            else if (needsAdminCount > 0 && performedCount == 0 && failedCount == 0)
            {
                StatusText = "RAM cleanup requires Administrator permission.";
                ActivityTitle = "Administrator permission required";
                ActivitySubtitle = "No RAM cleaning actions were performed. " + summary;
                RamLiveActivity = "No RAM was cleaned. Run Cleanup All as Administrator to perform these RAM cleaning actions. " + summary;
                LiveActivity = RamLiveActivity;
            }
            else if (needsAdminCount > 0 || failedCount > 0 || skippedCount > 0)
            {
                StatusText = performedCount > 0 ? "RAM cleanup finished with issues." : "RAM cleanup did not complete successfully.";
                ActivityTitle = performedCount > 0 ? "RAM cleanup finished with issues" : "RAM cleanup not completed";
                ActivitySubtitle = summary;
                RamLiveActivity = (performedCount > 0 ? "RAM cleanup finished with issues. " : "No RAM was cleaned. ") + summary;
                if (needsAdminCount > 0)
                    RamLiveActivity += " Run Cleanup All as Administrator for actions that require elevation.";
                LiveActivity = RamLiveActivity;
            }
            else
            {
                StatusText = "RAM cleanup finished.";
                ActivityTitle = "RAM cleanup finished";
                ActivitySubtitle = summary;
                RamLiveActivity = $"RAM cleanup finished. {summary}"; LiveActivity = RamLiveActivity;
            }
        }
        catch (OperationCanceledException)
        {
            foreach (var a in RamActions)
            {
                if (a.Status is ActionStatus.Running or ActionStatus.Pending)
                {
                    a.Update(new RamActionProgress
                    {
                        Name = a.Name,
                        Step = a.Step,
                        TotalSteps = a.Total,
                        Status = ActionStatus.Skipped,
                        Message = "Cancelled before this action completed.",
                        Details = "Operation was cancelled by the user.",
                        Elapsed = TimeSpan.Zero,
                        UsesUndocumentedApi = a.UsesUndocumentedApi
                    });
                }
            }
            StatusText = "RAM cleanup cancelled.";
            ActivityTitle = "RAM cleanup cancelled";
            ActivitySubtitle = "The operation was cancelled by the user.";
            RamLiveActivity = StatusText; LiveActivity = RamLiveActivity;
            RamReport = BuildRamCancelReport(); CleanupReport = RamReport;
            IsProgressIndeterminate = false;
        }
        catch (Exception ex)
        {
            _log.Error("RAM cleanup UI failure", ex);
            StatusText = "RAM cleanup failed: " + ex.Message;
            ActivityTitle = "RAM cleanup failed";
            ActivitySubtitle = ex.Message;
            RamLiveActivity = StatusText; LiveActivity = RamLiveActivity;
            RamReport = "RAM cleanup failed unexpectedly: " + ex; CleanupReport = RamReport;
            IsProgressIndeterminate = false;
        }
        finally
        {
            _opSw.Stop(); _timer.Stop(); Elapsed = _opSw.Elapsed.ToString(@"mm\:ss");
            _cts?.Dispose(); _cts = null;
            IsBusy = false;
            IsSpinnerVisible = false;
            IsProgressIndeterminate = false;
            UpdateRamDashboard();
        }
    }

    private static string BuildRamReport(RamCleanupReport report)
    {
        var successCount = report.Actions.Count(a => a.Status == ActionStatus.Success);
        var partialCount = report.Actions.Count(a => a.Status == ActionStatus.Partial);
        var failedCount = report.Actions.Count(a => a.Status == ActionStatus.Failed);
        var needsAdminCount = report.Actions.Count(a => a.Status == ActionStatus.NeedsAdmin);
        var skippedCount = report.Actions.Count(a => a.Status == ActionStatus.Skipped);
        var performedCount = successCount + partialCount;

        var lines = new List<string> { "RAM Cleanup Report" };
        if (needsAdminCount > 0 && performedCount == 0 && failedCount == 0 && !report.Cancelled)
        {
            lines.Add("");
            lines.Add("IMPORTANT: No RAM was cleaned. Cleanup All is not running as Administrator.");
            lines.Add("Run Cleanup All as Administrator to perform these RAM cleaning actions.");
        }
        lines.Add("");

        foreach (var a in report.Actions)
        {
            lines.Add($"{a.Step}. {a.Name}");
            lines.Add($"   Status: {StatusLabel(a.Status)}");
            lines.Add($"   Windows result: {a.Message}");
            lines.Add($"   Elapsed: {a.Elapsed.TotalSeconds:0.0}s");
            if (!string.IsNullOrWhiteSpace(a.Details)) lines.Add($"   Details: {a.Details}");
            lines.Add("");
        }

        if (report.Cancelled)
        {
            var ran = report.Actions.Count;
            for (int i = ran + 1; i <= 5; i++)
                lines.Add($"{i}. Action {i}: Cancelled/Skipped - not run because the operation was cancelled.");
            lines.Add("");
        }

        lines.Add("Summary");
        lines.Add($"  Completed: {successCount}");
        lines.Add($"  Partial: {partialCount}");
        lines.Add($"  Failed: {failedCount}");
        lines.Add($"  Administrator required: {needsAdminCount}");
        lines.Add($"  Skipped: {skippedCount}");
        lines.Add($"  Cancelled: {report.Cancelled}");
        lines.Add($"  Elevated: {report.WasElevated}");
        lines.Add($"  Total elapsed: {report.TotalElapsed:mm\\:ss}");
        lines.Add("");
        lines.Add("Note: A successful action does not guarantee a visible reduction in total RAM usage. Windows may reuse cached memory automatically.");
        return string.Join(Environment.NewLine, lines);
    }

    private string BuildRamCancelReport()
    {
        var lines = new List<string> { "RAM Cleanup Report (Cancelled)" };
        foreach (var a in RamActions)
        {
            lines.Add($"{a.Step}. {a.Name}");
            lines.Add($"   Status: {a.StatusDisplay}");
            lines.Add($"   Windows result: {a.Message}");
            lines.Add($"   Elapsed: {a.Elapsed}");
            if (!string.IsNullOrWhiteSpace(a.Details)) lines.Add($"   Details: {a.Details}");
            lines.Add("");
        }
        lines.Add("");
        lines.Add("Note: A successful action does not guarantee a visible reduction in total RAM usage. Windows may reuse cached memory automatically.");
        return string.Join(Environment.NewLine, lines);
    }

    private static string StatusLabel(ActionStatus status) => status switch
    {
        ActionStatus.Success => "Completed",
        ActionStatus.NeedsAdmin => "Administrator required",
        ActionStatus.Partial => "Partial",
        _ => status.ToString()
    };

    private async Task ScanAndPrepareCleanupAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        IsSpinnerVisible = true;
        _cts = new CancellationTokenSource();
        _opSw.Restart(); _timer.Start();
        CurrentOperation = "Scanning drives..."; DiskCurrentOperation = "Scanning drives...";
        ActivityTitle = "Scanning drives...";
        ActivitySubtitle = "Preparing disk scan...";
        Progress = 0;
        DiskProgress = 0;
        IsProgressIndeterminate = true;
        DiskIsProgressIndeterminate = true;
        StatusText = "Scanning drives for safe cleanup candidates...";
        DiskLiveActivity = "Preparing disk scan...";
        LiveActivity = DiskLiveActivity;
        AddActivity("Disk scan started", "Scanning all detected drives for safe cleanup candidates.", ActionStatus.Running);
        ScanCandidatesFound = 0;
        ScanDrivesScanned = 0;
        ScanDrivesTotal = 0;
        ScanLocationText = "";
        ScanDriveProgressText = "0/0 drives scanned";
        ScanResults.Clear();
        Candidates.Clear();
        DiskReport = "";
        CleanupReport = DiskReport;
        UpdateDiskDashboard();

        try
        {
            var progress = new Progress<DiskScanProgress>(p =>
            {
                ScanDrivesTotal = p.DrivesTotal;
                ScanDrivesScanned = p.DrivesScanned;
                ScanCandidatesFound = p.CandidatesFound;
                ScanLocationText = $"{p.CurrentDrive} ? {p.CurrentLocation}";
                ScanDriveProgressText = $"{p.DrivesScanned}/{p.DrivesTotal} drives scanned";
                IsProgressIndeterminate = !p.IsComplete;
                DiskIsProgressIndeterminate = !p.IsComplete;
                var scanPct = p.DrivesTotal <= 0 ? 0 : Math.Min(100, p.DrivesScanned * 100.0 / p.DrivesTotal);
                Progress = scanPct;
                DiskProgress = scanPct;
                CurrentOperation = p.IsComplete ? "Scan complete" : $"Scanning {p.CurrentDrive}...";
                DiskCurrentOperation = CurrentOperation;
                ActivityTitle = p.IsComplete ? "Scan complete" : "Scanning drives...";
                ActivitySubtitle = p.Message;
                StatusText = p.Message;
                DiskLiveActivity = p.Message;
                LiveActivity = DiskLiveActivity;
                UpdateDiskDashboard();
            });
            var results = await _drives.ScanAllAsync(progress, _cts.Token);
            foreach (var r in results)
            {
                ScanResults.Add(new DriveScanResultViewModel(r));
                foreach (var c in r.Candidates)
                {
                    var vm = new CleanupCandidateViewModel(c);
                    vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CleanupCandidateViewModel.IsSelected)) UpdateRecoverable(); };
                    Candidates.Add(vm);
                }
            }
            CandidatesView.Refresh();
            UpdateRecoverable();
            Progress = 100;
            DiskProgress = 100;
            IsProgressIndeterminate = false;
            DiskIsProgressIndeterminate = false;
            StatusText = $"Scan complete. {Candidates.Count} candidate(s) found across {results.Count} drive(s). Review selections, then click Confirm and Clean Selected.";
            DiskLiveActivity = $"Scan complete. Found {Candidates.Count} cleanup candidate(s) across {results.Count} drive(s). Review selections before cleaning.";
            LiveActivity = DiskLiveActivity;
            ActivityTitle = "Scan complete";
            ActivitySubtitle = $"{Candidates.Count} candidate(s) found across {results.Count} drive(s).";
            CurrentOperation = "Scan complete";
            DiskCurrentOperation = "Scan complete";
            ScanDriveProgressText = $"{results.Count}/{results.Count} drives scanned";
            LastDiskSummary = $"{Candidates.Count} candidates found across {results.Count} drive(s). Estimated selected: {TotalRecoverable}.";
            DiskReport = BuildScanReport(results);
            CleanupReport = DiskReport;
            UpdateDiskDashboard();
            AddActivity("Scan complete", LastDiskSummary, ActionStatus.Success);
        }
        catch (OperationCanceledException)
        {
            StatusText = "Scan cancelled.";
            DiskLiveActivity = StatusText;
            LiveActivity = DiskLiveActivity;
            ActivityTitle = "Scan cancelled";
            ActivitySubtitle = "Disk scan was cancelled by the user.";
            CurrentOperation = "Scan cancelled";
            DiskCurrentOperation = "Scan cancelled";
            LastDiskSummary = "Disk scan cancelled by user.";
            IsProgressIndeterminate = false;
            DiskIsProgressIndeterminate = false;
            AddActivity("Scan cancelled", "Disk scan was cancelled by the user.", ActionStatus.Skipped);
        }
        catch (Exception ex)
        {
            _log.Error("Scan failed", ex);
            StatusText = "Scan failed: " + ex.Message;
            DiskLiveActivity = StatusText;
            LiveActivity = DiskLiveActivity;
            ActivityTitle = "Scan failed";
            ActivitySubtitle = ex.Message;
            CurrentOperation = "Scan failed";
            DiskCurrentOperation = "Scan failed";
            LastDiskSummary = StatusText;
            DiskReport = "Scan failed: " + ex;
            CleanupReport = DiskReport;
            IsProgressIndeterminate = false;
            DiskIsProgressIndeterminate = false;
            AddActivity("Scan failed", ex.Message, ActionStatus.Failed);
        }
        finally
        {
            _opSw.Stop(); _timer.Stop(); Elapsed = _opSw.Elapsed.ToString(@"mm\:ss");
            _cts?.Dispose(); _cts = null;
            IsBusy = false;
            IsSpinnerVisible = false;
            IsProgressIndeterminate = false;
            DiskIsProgressIndeterminate = false;
            UpdateDiskDashboard();
        }
    }

    private async Task ExecuteCleanupAsync()
    {
        if (IsBusy) return;
        var selected = Candidates.Where(c => c.IsSelected && !c.IsProtected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("No selected cleanup items.", "Cleanup All", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var bytes = selected.Sum(c => c.SizeBytes);
        var categories = selected.GroupBy(c => c.Category).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{g.Key}: {g.Count()}");
        var drives = selected.GroupBy(c => c.DriveRoot).OrderBy(g => g.Key).Select(g => g.Key);
        var confirm = MessageBox.Show(
            $"You selected {selected.Count} item(s) on {string.Join(", ", drives)}.\n" +
            $"Estimated selected size: {FormatBytes(bytes)}.\n\n" +
            "Top categories:\n- " + string.Join("\n- ", categories) + "\n\n" +
            "Only selected, non-protected items will be cleaned. Protected, review-required, personal, or system-sensitive items are not auto-selected. " +
            "Locked, in-use, or permission-restricted files will be skipped and reported.\n\nProceed with cleanup?",
            "Final Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        IsBusy = true;
        IsSpinnerVisible = true;
        _cts = new CancellationTokenSource();
        _opSw.Restart(); _timer.Start();
        CurrentOperation = "Cleaning selected files...";
        DiskCurrentOperation = "Cleaning selected files...";
        ActivityTitle = "Cleaning selected files...";
        ActivitySubtitle = "Preparing cleanup...";
        Progress = 0;
        DiskProgress = 0;
        IsProgressIndeterminate = false;
        DiskIsProgressIndeterminate = false;
        StatusText = "Cleaning selected items...";
        DiskLiveActivity = "Preparing cleanup...";
        LiveActivity = DiskLiveActivity;
        AddActivity("Disk cleanup started", $"Cleaning {selected.Count} selected item(s).", ActionStatus.Running);
        CleanupCompleted = 0;
        CleanupTotal = selected.Count;
        CleanupBytesReclaimed = 0;
        CleanupCurrentItem = "";
        CleanupCurrentCategory = "";
        UpdateDiskDashboard();

        try
        {
            var progress = new Progress<DiskCleanupProgress>(p =>
            {
                CleanupTotal = p.TotalItems;
                CleanupCompleted = p.CompletedItems;
                CleanupBytesReclaimed = p.BytesReclaimed;
                CleanupCurrentItem = p.CurrentPath;
                CleanupCurrentCategory = p.CurrentCategory;
                var pct = p.TotalItems <= 0 ? 100 : Math.Min(100, p.CompletedItems * 100.0 / p.TotalItems);
                Progress = pct;
                DiskProgress = pct;
                IsProgressIndeterminate = false;
                DiskIsProgressIndeterminate = false;
                CurrentOperation = p.IsComplete ? "Cleanup complete" : "Cleaning selected files...";
                DiskCurrentOperation = CurrentOperation;
                ActivityTitle = p.IsComplete ? "Cleanup complete" : "Cleaning selected files...";
                ActivitySubtitle = p.Message;
                StatusText = p.Message;
                DiskLiveActivity = p.IsComplete
                    ? p.Message
                    : $"Completed {p.CompletedItems} of {p.TotalItems}. {p.CurrentStatus}: {p.CurrentPath}";
                if (string.IsNullOrWhiteSpace(p.CurrentPath) && !string.IsNullOrWhiteSpace(p.Message))
                    DiskLiveActivity = p.Message;
                LiveActivity = DiskLiveActivity;
                UpdateDiskDashboard();
                if (p.IsComplete || p.CompletedItems % 5 == 0 || p.CurrentStatus is ActionStatus.Failed or ActionStatus.NeedsAdmin or ActionStatus.Skipped)
                    AddActivity(p.IsComplete ? "Disk cleanup complete" : p.CurrentStatus.ToString(), string.IsNullOrWhiteSpace(p.CurrentPath) ? p.Message : p.CurrentPath, p.IsComplete ? ActionStatus.Success : p.CurrentStatus);
            });
            var reports = await _drives.CleanAsync(selected.Select(c => c.Model), progress, _cts.Token);
            DiskReport = BuildCleanupReport(reports);
            CleanupReport = DiskReport;
            StatusText = "Cleanup finished.";
            DiskLiveActivity = $"Cleanup finished. Completed {CleanupCompleted} of {CleanupTotal} item(s). Recovered space: {CleanupCandidate.FormatBytes(CleanupBytesReclaimed)}.";
            LiveActivity = DiskLiveActivity;
            ActivityTitle = "Cleanup complete";
            ActivitySubtitle = $"Recovered space: {CleanupCandidate.FormatBytes(CleanupBytesReclaimed)}.";
            DiskCurrentOperation = "Cleanup complete";
            DiskProgress = 100;
            DiskIsProgressIndeterminate = false;
            LastDiskSummary = $"Cleanup finished. Recovered {CleanupCandidate.FormatBytes(CleanupBytesReclaimed)}. {CleanupCompleted}/{CleanupTotal} item(s).";
            AddActivity("Cleanup complete", LastDiskSummary, ActionStatus.Success);
            await ScanAndPrepareCleanupAsyncQuiet();
        }
        catch (OperationCanceledException)
        {
            StatusText = "Cleanup cancelled.";
            DiskLiveActivity = StatusText;
            LiveActivity = DiskLiveActivity;
            ActivityTitle = "Cleanup cancelled";
            ActivitySubtitle = "Disk cleanup was cancelled by the user.";
            DiskCurrentOperation = "Cleanup cancelled";
            LastDiskSummary = "Disk cleanup cancelled by user.";
            DiskIsProgressIndeterminate = false;
            AddActivity("Cleanup cancelled", "Disk cleanup was cancelled by the user.", ActionStatus.Skipped);
        }
        catch (Exception ex)
        {
            _log.Error("Cleanup failed", ex);
            StatusText = "Cleanup failed: " + ex.Message;
            DiskLiveActivity = StatusText;
            LiveActivity = DiskLiveActivity;
            ActivityTitle = "Cleanup failed";
            ActivitySubtitle = ex.Message;
            DiskCurrentOperation = "Cleanup failed";
            LastDiskSummary = StatusText;
            DiskIsProgressIndeterminate = false;
            DiskReport = (DiskReport ?? "") + "\n\nCleanup failed: " + ex;
            CleanupReport = DiskReport;
            AddActivity("Cleanup failed", ex.Message, ActionStatus.Failed);
        }
        finally
        {
            _opSw.Stop(); _timer.Stop(); Elapsed = _opSw.Elapsed.ToString(@"mm\:ss");
            _cts?.Dispose(); _cts = null;
            IsBusy = false;
            IsSpinnerVisible = false;
            IsProgressIndeterminate = false;
            DiskIsProgressIndeterminate = false;
            UpdateDiskDashboard();
        }
    }

private async Task ScanAndPrepareCleanupAsyncQuiet()
    {
        try
        {
            var results = await _drives.ScanAllAsync(null, CancellationToken.None);
            ScanResults.Clear(); Candidates.Clear();
            foreach (var r in results)
            {
                ScanResults.Add(new DriveScanResultViewModel(r));
                foreach (var c in r.Candidates)
                {
                    var vm = new CleanupCandidateViewModel(c);
                    vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CleanupCandidateViewModel.IsSelected)) UpdateRecoverable(); };
                    Candidates.Add(vm);
                }
            }
            CandidatesView.Refresh();
            UpdateRecoverable();
        }
        catch (Exception ex) { _log.Warn("Post-clean rescan failed: " + ex.Message); }
    }

    private void Cancel() => _cts?.Cancel();

    private void RequestAdminRestart()
    {
        var confirm = MessageBox.Show(
            "Some RAM cleanup actions and protected cleanup locations may require Administrator permission.\n\n" +
            "Cleanup All can restart as Administrator. Windows will show a permission prompt. " +
            "If you decline, the app will remain in normal mode.\n\nRestart as Administrator now?",
            "Administrator Permission", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;
        if (_elevation.TryRelaunchElevated())
        {
            Application.Current.Shutdown();
        }
        else
        {
            StatusText = "Administrator restart was declined or failed. Continuing in normal mode.";
        }
    }

    private void SetSelection(bool selected)
    {
        foreach (var c in Candidates)
        {
            if (c.IsProtected)
            {
                c.IsSelected = false;
                continue;
            }

            // "Select All Safe" must only select genuinely safe, non-review items.
            c.IsSelected = selected && CleanupAll.Core.Safety.CleanupSelectionRules.IsGenuinelySafeForBulkSelect(c.Model);
        }
        UpdateRecoverable();
        ExecuteCleanupCommand.RaiseCanExecuteChanged();
        var msg = selected
            ? "Selected genuinely safe cleanup items only. Review-required and protected items remain unselected."
            : "Cleared selection for all cleanup items.";
        StatusText = msg;
        if (!IsBusy) { LiveActivity = msg; ActivitySubtitle = msg; DiskLiveActivity = msg; AddActivity("Selection updated", msg, ActionStatus.Pending); }
        UpdateDiskDashboard();
    }

    internal static bool IsGenuinelySafeForBulkSelect(CleanupCandidate c)
        => CleanupAll.Core.Safety.CleanupSelectionRules.IsGenuinelySafeForBulkSelect(c);

    public void UpdateRecoverable()
    {
        var bytes = Candidates.Where(c => c.IsSelected && !c.IsProtected).Sum(c => c.SizeBytes);
        TotalRecoverable = FormatBytes(bytes);
        ExecuteCleanupCommand.RaiseCanExecuteChanged();
        SelectAllCommand.RaiseCanExecuteChanged();
        SelectNoneCommand.RaiseCanExecuteChanged();
        UpdateDiskDashboard();
    }

    private static string BuildScanReport(IReadOnlyList<DriveScanResult> results)
    {
        var lines = new List<string> { "Disk Scan Report" };
        foreach (var r in results)
        {
            lines.Add($"\n[{r.Drive.Root}] {r.Drive.Name} - {(r.Scanned ? "Scanned" : "Not scanned")}{(r.Error is null ? "" : " - " + r.Error)}");
            lines.Add($"  Candidates: {r.Candidates.Count}, Estimated selected: {CleanupCandidate.FormatBytes(r.EstimatedSelectedBytes)}");
            foreach (var w in r.Warnings.Take(8)) lines.Add($"  Warning: {w}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static string BuildCleanupReport(IReadOnlyList<DriveCleanupReport> reports)
    {
        var lines = new List<string> { "Disk Cleanup Report" };
        long total = 0;
        foreach (var r in reports)
        {
            total += r.BytesReclaimed;
            lines.Add($"\n[{r.Drive.Root}] Reclaimed: {CleanupCandidate.FormatBytes(r.BytesReclaimed)} | Success: {r.Succeeded} | Skipped/NeedsAdmin: {r.Skipped} | Failed: {r.Failed}");
            foreach (var i in r.Items.Take(200))
                lines.Add($"  - {i.Status}: {i.Path} | {i.Message}{(i.BytesReclaimed > 0 ? " | " + CleanupCandidate.FormatBytes(i.BytesReclaimed) : "")}");
            if (r.Items.Count > 200) lines.Add($"  ... {r.Items.Count - 200} more items");
        }
        lines.Add($"\nTotal reclaimed: {CleanupCandidate.FormatBytes(total)}");
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatBytes(long bytes) => CleanupCandidate.FormatBytes(bytes);
}

public sealed class DriveScanResultViewModel
{
    public DriveScanResultViewModel(DriveScanResult model)
    {
        Model = model;
        Root = model.Drive.Root;
        Name = model.Drive.Name;
        Status = model.Scanned ? "Scanned" : model.Error ?? "Skipped";
        CandidateCount = model.Candidates.Count;
        Estimated = CleanupCandidate.FormatBytes(model.EstimatedSelectedBytes);
    }
    public DriveScanResult Model { get; }
    public string Root { get; }
    public string Name { get; }
    public string Status { get; }
    public int CandidateCount { get; }
    public string Estimated { get; }
}
