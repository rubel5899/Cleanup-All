using CleanupAll.Core.Models;

namespace CleanupAll.Core.Safety;

public static class CleanupSelectionRules
{
    public static bool IsGenuinelySafeForBulkSelect(CleanupCandidate c)
    {
        if (c.IsProtected) return false;

        // Never bulk-select review-required/uncertain items.
        var reason = c.Reason ?? string.Empty;
        var protection = c.ProtectionReason ?? string.Empty;
        if (reason.Contains("review before deletion", StringComparison.OrdinalIgnoreCase)) return false;
        if (reason.Contains("Review required", StringComparison.OrdinalIgnoreCase)) return false;
        if (reason.Contains("purpose is unknown", StringComparison.OrdinalIgnoreCase)) return false;
        if (reason.Contains("unknown", StringComparison.OrdinalIgnoreCase) && c.Category is "Empty Folder" or "Temporary File" or "Temporary Folder" or "Cache Folder") return false;
        if (protection.Contains("Review required", StringComparison.OrdinalIgnoreCase)) return false;
        if (protection.Contains("not auto-selected", StringComparison.OrdinalIgnoreCase)) return false;

        return c.Category is "Windows Temp" or "User Temp" or "App Temp" or "Browser Cache" or "Windows Error Reports" or "Crash Dumps" or "DirectX Shader Cache";
    }
}
