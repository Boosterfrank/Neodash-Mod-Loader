using Neodash_Mod_Loader.Models;
using Neodash_Mod_Loader.Services;
using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed class DialogOperationTests
{
    [Fact]
    public async Task RejectedGuardSkipsConfirmationAndOperation()
    {
        var dialogs = new FakeDialogs();
        bool ran = false;
        bool result = await new DialogOperation(dialogs, "Test")
            .When(() => Task.FromResult(false))
            .Confirm("Confirm", "Continue?", "Yes")
            .RunAsync((_, _) => { ran = true; return Task.CompletedTask; });

        Assert.False(result);
        Assert.False(ran);
        Assert.Equal(0, dialogs.Confirmations);
        Assert.Equal(0, dialogs.Runs);
    }

    [Fact]
    public async Task ConfirmationAndCancellationPolicyReachDialog()
    {
        var dialogs = new FakeDialogs();
        bool ran = false;
        bool result = await new DialogOperation(dialogs, "Test")
            .Confirm("Confirm", "Continue?", "Yes")
            .WithoutCancellation()
            .RunAsync((_, _) => { ran = true; return Task.CompletedTask; });

        Assert.True(result);
        Assert.True(ran);
        Assert.Equal(1, dialogs.Confirmations);
        Assert.Equal(1, dialogs.Runs);
        Assert.False(dialogs.AllowCancellation);
    }

    [Fact]
    public async Task RejectedConfirmationDoesNotStartOperation()
    {
        var dialogs = new FakeDialogs { ConfirmResult = false };
        bool result = await new DialogOperation(dialogs, "Test")
            .Confirm("Confirm", "Continue?", "Yes")
            .RunAsync((_, _) => throw new InvalidOperationException());

        Assert.False(result);
        Assert.Equal(1, dialogs.Confirmations);
        Assert.Equal(0, dialogs.Runs);
    }

    [Fact]
    public async Task BatchStopsBeforeNextItemWhenCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        List<string> ran = [];
        List<OperationProgress> reports = [];
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ItemOperations.RunAsync(
            new[] { "First", "Second" }, new InlineProgress(reports.Add), cancellation.Token, item => item,
            (item, _, _) => { ran.Add(item); cancellation.Cancel(); return Task.CompletedTask; }));

        Assert.Equal(new[] { "First" }, ran);
        Assert.Equal(2, reports.Count);
        Assert.Contains("1 of 2: First", reports[0].Message);
        Assert.Equal(50, reports[1].Percent);
    }

    private sealed class InlineProgress(Action<OperationProgress> report) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value) => report(value);
    }

    private sealed class FakeDialogs : IUserDialogs
    {
        public bool IsDialogOpen => false;
        public int Confirmations { get; private set; }
        public int Runs { get; private set; }
        public bool AllowCancellation { get; private set; }
        public bool ConfirmResult { get; init; } = true;
        public Task ShowMessageAsync(string title, string message) => Task.CompletedTask;
        public Task<bool> ConfirmAsync(string title, string message, string primary = "Continue") { Confirmations++; return Task.FromResult(ConfirmResult); }
        public Task<UnsavedChangesChoice> AskUnsavedChangesAsync(string message) => throw new NotSupportedException();
        public async Task<bool> RunAsync(string title, Func<IProgress<OperationProgress>, CancellationToken, Task> action, bool allowCancellation = true)
        {
            Runs++;
            AllowCancellation = allowCancellation;
            await action(new InlineProgress(_ => { }), CancellationToken.None);
            return true;
        }
    }
}
