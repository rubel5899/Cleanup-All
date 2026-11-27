using CleanupAll.Core.Models;
using CleanupAll.Core.Services;
using Xunit;

namespace CleanupAll.Core.Tests;

public class RamCleanupServiceTests
{
    private sealed class FakeElevation : IElevationService { public bool IsElevated { get; set; } public bool TryRelaunchElevated(string? arguments = null) => false; }
    private sealed class FakeLogger : IAppLogger { public List<string> Messages { get; } = new(); public string LogPath => "test.log"; public void Info(string m) => Messages.Add("INFO:" + m); public void Warn(string m) => Messages.Add("WARN:" + m); public void Error(string m, Exception? ex = null) => Messages.Add("ERR:" + m); }

    [Fact]
    public void GetActions_ReturnsFiveActionsInOrder()
    {
        var svc = new RamCleanupService(new FakeElevation(), new FakeLogger());
        var actions = svc.GetActions();
        Assert.Equal(5, actions.Count);
        Assert.Equal("Empty Working Sets", actions[0].Name);
        Assert.Equal("Empty System Working Set", actions[1].Name);
        Assert.Equal("Empty Modified Page List", actions[2].Name);
        Assert.Equal("Empty Standby List", actions[3].Name);
        Assert.Equal("Empty Priority 0 Standby List", actions[4].Name);
        Assert.False(actions[0].UsesUndocumentedApi);
        Assert.False(actions[1].UsesUndocumentedApi);
        Assert.True(actions[2].UsesUndocumentedApi);
        Assert.True(actions[3].UsesUndocumentedApi);
        Assert.True(actions[4].UsesUndocumentedApi);
    }

    [Fact]
    public async Task RunAllAsync_WhenNotElevated_ReportsNeedsAdmin()
    {
        var svc = new RamCleanupService(new FakeElevation { IsElevated = false }, new FakeLogger());
        var progress = new List<RamActionProgress>();
        var report = await svc.RunAllAsync(new Progress<RamActionProgress>(progress.Add));
        Assert.Equal(5, report.Actions.Count);
        Assert.All(report.Actions, a => Assert.Equal(ActionStatus.NeedsAdmin, a.Status));
        Assert.False(report.WasElevated);
    }

    [Fact]
    public async Task RunAllAsync_WhenCancelledBeforeStart_MarksAllSkipped()
    {
        var svc = new RamCleanupService(new FakeElevation { IsElevated = false }, new FakeLogger());
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var progress = new List<RamActionProgress>();
        var report = await svc.RunAllAsync(new Progress<RamActionProgress>(progress.Add), cts.Token);
        Assert.True(report.Cancelled);
        Assert.Equal(5, report.Actions.Count);
        Assert.All(report.Actions, a => Assert.Equal(ActionStatus.Skipped, a.Status));
    }

    private sealed class ImmediateProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    [Fact]
    public async Task RunAllAsync_ReportsRunningThenTerminalPerActionInOrder()
    {
        var svc = new RamCleanupService(new FakeElevation { IsElevated = false }, new FakeLogger());
        var progress = new List<RamActionProgress>();
        var report = await svc.RunAllAsync(new ImmediateProgress<RamActionProgress>(p => { lock (progress) progress.Add(p); }));

        Assert.Equal(5, report.Actions.Count);
        for (int step = 1; step <= 5; step++)
        {
            List<RamActionProgress> stepEvents;
            lock (progress) stepEvents = progress.Where(x => x.Step == step).ToList();
            Assert.Contains(stepEvents, x => x.Status == ActionStatus.Running);
            Assert.Contains(stepEvents, x => x.Status != ActionStatus.Running);
            var runIdx = stepEvents.FindIndex(x => x.Status == ActionStatus.Running);
            var termIdx = stepEvents.FindIndex(x => x.Status != ActionStatus.Running);
            Assert.True(runIdx >= 0 && termIdx > runIdx, $"Step {step} should report Running before terminal.");
        }
    }
}
