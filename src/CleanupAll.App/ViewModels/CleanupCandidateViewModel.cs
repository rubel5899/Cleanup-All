using CleanupAll.Core.Models;

namespace CleanupAll.App.ViewModels;

public sealed class CleanupCandidateViewModel : ViewModelBase
{
    private bool _isSelected;
    public CleanupCandidate Model { get; }
    public CleanupCandidateViewModel(CleanupCandidate model) { Model = model; _isSelected = model.IsSelected; }
    public string DriveRoot => Model.DriveRoot;
    public string Path => Model.Path;
    public string Category => Model.Category;
    public string Reason => Model.Reason;
    public string Size => CleanupCandidate.FormatBytes(Model.SizeBytes);
    public long SizeBytes => Model.SizeBytes;
    public bool IsProtected => Model.IsProtected;
    public bool IsHidden => Model.IsHidden;
    public string? ProtectionReason => Model.ProtectionReason;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (Model.IsProtected) return;
            if (Set(ref _isSelected, value)) Model.IsSelected = value;
        }
    }
}
