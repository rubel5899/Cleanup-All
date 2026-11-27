namespace CleanupAll.Core.Models;

public sealed class OperationResult
{
    public ActionStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? Details { get; init; }

    public static OperationResult Ok(string message, string? details = null) => new() { Status = ActionStatus.Success, Message = message, Details = details };
    public static OperationResult Partial(string message, string? details = null) => new() { Status = ActionStatus.Partial, Message = message, Details = details };
    public static OperationResult Fail(string message, string? details = null) => new() { Status = ActionStatus.Failed, Message = message, Details = details };
    public static OperationResult NeedsAdmin(string message, string? details = null) => new() { Status = ActionStatus.NeedsAdmin, Message = message, Details = details };
    public static OperationResult Skipped(string message, string? details = null) => new() { Status = ActionStatus.Skipped, Message = message, Details = details };
}
