namespace CleanupAll.Core.Models;

public enum ActionStatus
{
    Pending = 0,
    Running = 1,
    Success = 2,
    Partial = 3,
    Failed = 4,
    NeedsAdmin = 5,
    Skipped = 6
}
