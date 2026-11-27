namespace CleanupAll.Core.Models;

public sealed class RamActionProgress
{
    public required string Name { get; init; }
    public required int Step { get; init; }
    public required int TotalSteps { get; init; }
    public ActionStatus Status { get; set; } = ActionStatus.Pending;
    public string Message { get; set; } = string.Empty;
    public string? Details { get; set; }
    public TimeSpan Elapsed { get; set; }
    public bool UsesUndocumentedApi { get; init; }
}
