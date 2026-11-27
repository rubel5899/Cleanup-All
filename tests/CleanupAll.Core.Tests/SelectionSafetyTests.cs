using CleanupAll.Core.Models;
using CleanupAll.Core.Safety;

namespace CleanupAll.Core.Tests;

public class SelectionSafetyTests
{
    [Fact]
    public void SelectAllSafe_ExcludesProtectedReviewRequiredAndUnknownItems()
    {
        var candidates = new[]
        {
            new CleanupCandidate { DriveRoot="C:\\", Path="C:\\Windows\\Temp\\a.tmp", Category="Windows Temp", Reason="Windows temporary files. Safe to remove if not in use.", IsDirectory=false, IsHidden=false, SizeBytes=1, IsSelected=true, IsProtected=false },
            new CleanupCandidate { DriveRoot="C:\\", Path="C:\\Users\\x\\AppData\\Local\\Temp\\b.tmp", Category="User Temp", Reason="safe", IsDirectory=false, IsHidden=false, SizeBytes=1, IsSelected=true, IsProtected=false },
            new CleanupCandidate { DriveRoot="D:\\", Path="D:\\Temp\\review.tmp", Category="Temporary Folder", Reason="Review before deletion.", IsDirectory=false, IsHidden=false, SizeBytes=1, IsSelected=false, IsProtected=true, ProtectionReason="Review required - folder contents were inspected but not confirmed as universally safe." },
            new CleanupCandidate { DriveRoot="D:\\", Path="D:\\EmptyUnknown", Category="Empty Folder", Reason="Empty folder. Review before deleting; it may be used by an application.", IsDirectory=true, IsHidden=false, SizeBytes=0, IsSelected=false, IsProtected=true, ProtectionReason="Empty folder - not auto-selected because its purpose is unknown." },
            new CleanupCandidate { DriveRoot="D:\\", Path="D:\\cache\\file.bin", Category="Cache Folder", Reason="Temp/cache folder. Contents inspected; review before deletion.", IsDirectory=false, IsHidden=false, SizeBytes=1, IsSelected=false, IsProtected=true, ProtectionReason="Review required - folder contents were inspected but not confirmed as universally safe." },
        };

        foreach (var c in candidates) c.IsSelected = CleanupSelectionRules.IsGenuinelySafeForBulkSelect(c);

        Assert.True(candidates[0].IsSelected);
        Assert.True(candidates[1].IsSelected);
        Assert.False(candidates[2].IsSelected);
        Assert.False(candidates[3].IsSelected);
        Assert.False(candidates[4].IsSelected);
    }

    [Fact]
    public void SelectAllSafe_NeverSelectsProtectedEvenIfCategoryLooksSafe()
    {
        var c = new CleanupCandidate
        {
            DriveRoot="C:\\",
            Path="C:\\Windows\\Temp\\secret.tmp",
            Category="Windows Temp",
            Reason="safe",
            IsDirectory=false,
            IsHidden=false,
            SizeBytes=1,
            IsSelected=false,
            IsProtected=true,
            ProtectionReason="Protected/review-required item."
        };

        Assert.False(CleanupSelectionRules.IsGenuinelySafeForBulkSelect(c));
    }
}
