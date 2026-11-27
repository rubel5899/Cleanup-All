using CleanupAll.Core.Safety;
using Xunit;

namespace CleanupAll.Core.Tests;

public class PathSafetyTests
{
    [Fact]
    public void IsSameOrSubPath_ReturnsTrue_ForSubdirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "CleanupAllTestRoot");
        var child = Path.Combine(root, "child", "file.txt");
        Assert.True(PathSafety.IsSameOrSubPath(child, root));
    }

    [Fact]
    public void IsSameOrSubPath_ReturnsFalse_ForDifferentRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "CleanupAllTestRoot");
        var other = Path.Combine(Path.GetTempPath(), "OtherRoot", "file.txt");
        Assert.False(PathSafety.IsSameOrSubPath(other, root));
    }

    [Fact]
    public void IsProtectedSystemPath_ProtectsWindowsDir()
    {
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.True(PathSafety.IsProtectedSystemPath(Path.Combine(win, "System32")));
    }

    [Fact]
    public void IsProtectedSystemPath_ProtectsUserDocuments()
    {
        var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
        Assert.True(PathSafety.IsProtectedSystemPath(docs));
    }

    [Fact]
    public void IsAllowedTempCleanupPath_AllowsUserTemp()
    {
        var temp = Path.GetTempPath();
        var file = Path.Combine(temp, "abc.tmp");
        Assert.True(PathSafety.IsAllowedTempCleanupPath(file));
    }
}
