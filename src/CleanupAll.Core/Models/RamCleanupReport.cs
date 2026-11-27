namespace CleanupAll.Core.Models;

public sealed class RamCleanupReport
{
    public List<RamActionProgress> Actions { get; } = new();
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.Now;
    public DateTimeOffset? FinishedAt { get; set; }
    public TimeSpan TotalElapsed => (FinishedAt ?? DateTimeOffset.Now) - StartedAt;
    public bool WasElevated { get; init; }
    public bool Cancelled { get; set; }
}
