using System.Text;

namespace CleanupAll.Core.Services;

public interface IAppLogger
{
    string LogPath { get; }
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
}

public sealed class AppLogger : IAppLogger
{
    private readonly object _lock = new();
    public string LogPath { get; }

    public AppLogger(string? path = null)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CleanupAll", "logs");
        Directory.CreateDirectory(dir);
        LogPath = path ?? Path.Combine(dir, $"cleanupall-{DateTime.Now:yyyyMMdd}.log");
    }

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message, Exception? ex = null) => Write("ERROR", ex is null ? message : $"{message}: {ex}");

    private void Write(string level, string message)
    {
        var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {message}{Environment.NewLine}";
        lock (_lock)
        {
            File.AppendAllText(LogPath, line, Encoding.UTF8);
        }
    }
}
