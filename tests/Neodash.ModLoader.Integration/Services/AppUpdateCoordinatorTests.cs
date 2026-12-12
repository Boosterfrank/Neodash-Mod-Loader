using Neodash_Mod_Loader.Core.Updates;
using Neodash_Mod_Loader.Models;
using Neodash_Mod_Loader.Services;
using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed class AppUpdateCoordinatorTests
{
    [Fact]
    public async Task CancellationAtDownloadCompletionDoesNotLaunchTheWorker()
    {
        using var fixture = new Fixture();
        fixture.Updates.AfterDownload = fixture.Dialogs.Cancellation.Cancel;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Updates.Downloads);
        Assert.Empty(fixture.Launcher.Opened);
        Assert.Empty(fixture.Dialogs.Messages);
    }

    [Fact]
    public async Task ManualCheckShowsProgressAndLaunchesOnlyAfterDownload()
    {
        using var fixture = new Fixture();
        await fixture.Coordinator.CheckAsync(showUpToDate: true);
        Assert.Equal(["Check for application updates", "Download application update"], fixture.Dialogs.Operations);
        Assert.Contains(fixture.Dialogs.Progress, value => value.Message == "Checking for updates…");
        Assert.Equal(["staging"], fixture.Launcher.Opened);
        Assert.Equal(1, fixture.Updates.Downloads);
    }

    [Fact]
    public async Task CancelledCheckDoesNotClaimTheAppIsCurrentOrDownloadAnything()
    {
        using var fixture = new Fixture();
        fixture.Dialogs.CancelOperation = "Check for application updates";
        await fixture.Coordinator.CheckAsync(showUpToDate: true);
        Assert.Empty(fixture.Dialogs.Messages);
        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.Empty(fixture.Launcher.Opened);
    }

    [Fact]
    public async Task AcceptedStartupUpdateReportsWorkerLaunchFailures()
    {
        using var fixture = new Fixture();
        fixture.Launcher.Error = new IOException("Update helper could not start");
        await fixture.Coordinator.CheckAsync();
        var error = Assert.Single(fixture.Dialogs.Messages);
        Assert.Equal("Application update failed", error.Title);
        Assert.Contains("Update helper could not start", error.Message);
        Assert.Single(fixture.Diagnostics.Errors);
    }

    [Fact]
    public async Task DownloadFailureAndCancellationNeverStartTheWorker()
    {
        using var fixture = new Fixture();
        fixture.Updates.Error = new IOException("Offline");
        await fixture.Coordinator.CheckAsync();
        Assert.Contains(fixture.Dialogs.Messages, item => item.Message.Contains("Offline", StringComparison.Ordinal));
        Assert.Empty(fixture.Launcher.Opened);
        fixture.Updates.Error = null;
        fixture.Dialogs.CancelOperation = "Download application update";
        await fixture.Coordinator.CheckAsync();
        Assert.Empty(fixture.Launcher.Opened);
        Assert.Equal(1, fixture.Updates.Downloads);
    }

    [Fact]
    public async Task PendingChangesRequireExplicitSaveAndDownloadConsent()
    {
        using var fixture = new Fixture();
        fixture.Edits.HasUnsavedChanges = true;
        fixture.Dialogs.Accept = false;
        await fixture.Coordinator.CheckAsync();

        Assert.Equal("Save and download", fixture.Dialogs.ConfirmationButton);
        Assert.Contains("save your mod changes", fixture.Dialogs.ConfirmationMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, fixture.Edits.Saves);
        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.True(fixture.Edits.HasUnsavedChanges);

        fixture.Dialogs.Accept = true;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Edits.Saves);
        Assert.Equal(1, fixture.Updates.Downloads);
        Assert.Single(fixture.Launcher.Opened);
    }

    [Fact]
    public async Task DownloadConsentCannotSaveEditsCreatedAfterThePromptOpened()
    {
        using var fixture = new Fixture();
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Dialogs.ConfirmationAnswer = answer.Task;
        Task check = fixture.Coordinator.CheckAsync();
        Assert.Equal("Download update", fixture.Dialogs.ConfirmationButton);

        fixture.Edits.HasUnsavedChanges = true;
        answer.SetResult(true);
        await check;

        Assert.True(fixture.Edits.HasUnsavedChanges);
        Assert.Equal(0, fixture.Edits.Saves);
        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.Empty(fixture.Launcher.Opened);
        Assert.Equal("Update postponed", Assert.Single(fixture.Dialogs.Messages).Title);
    }

    [Fact]
    public async Task PostponedUpdateCanBeRetriedAfterStagingCleanupFails()
    {
        using var fixture = new Fixture();
        fixture.Launcher.Accept = false;
        fixture.Updates.DiscardError = new IOException("Staging file in use.");
        await fixture.Coordinator.CheckAsync();
        Assert.Same(fixture.Updates.DiscardError, Assert.Single(fixture.Diagnostics.Errors));

        fixture.Updates.DiscardError = null;
        fixture.Launcher.Accept = true;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(2, fixture.Updates.Checks);
        Assert.Equal(2, fixture.Launcher.Opened.Count);
        Assert.Single(fixture.Updates.Discarded);
    }

    [Fact]
    public async Task DecliningUpdateOrFailedPendingSavePreventsDownload()
    {
        using var fixture = new Fixture();
        fixture.Dialogs.Accept = false;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(0, fixture.Updates.Downloads);
        fixture.Dialogs.Accept = true;
        fixture.Edits.HasUnsavedChanges = true;
        fixture.Edits.SaveResult = false;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Edits.Saves);
        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.Empty(fixture.Launcher.Opened);
    }

    [Fact]
    public async Task CurrentVersionIsReportedOnlyForManualChecks()
    {
        using var fixture = new Fixture();
        fixture.Updates.Version = null;
        await fixture.Coordinator.CheckAsync();
        Assert.Empty(fixture.Dialogs.Messages);
        await fixture.Coordinator.CheckAsync(showUpToDate: true);
        Assert.Equal("No update available", Assert.Single(fixture.Dialogs.Messages).Title);
    }

    [Fact]
    public async Task ConcurrentChecksAreIgnoredAndDisposalCancelsTheRequest()
    {
        using var fixture = new Fixture();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Updates.Find = async token => { started.SetResult(); await Task.Delay(Timeout.InfiniteTimeSpan, token); return null; };
        Task check = fixture.Coordinator.CheckAsync();
        await started.Task;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Updates.Checks);
        fixture.Coordinator.Dispose();
        await check;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Updates.Checks);
        Assert.Empty(fixture.Dialogs.Messages);
        Assert.Empty(fixture.Launcher.Opened);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BackgroundCheckDoesNotInterruptWorkStartedDuringLookup(bool dialogOpen)
    {
        using var fixture = new Fixture();
        var result = new TaskCompletionSource<AppUpdateRelease?>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Updates.Find = _ => result.Task;
        Task check = fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Updates.Checks);
        Assert.False(check.IsCompleted);

        fixture.Dialogs.IsDialogOpen = dialogOpen;
        fixture.Workspace.IsBusy = !dialogOpen;
        result.SetResult(FakeUpdates.NewRelease());
        await check;

        Assert.Equal(0, fixture.Dialogs.Confirmations);
        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.Empty(fixture.Dialogs.Messages);
        Assert.Empty(fixture.Launcher.Opened);

        fixture.Dialogs.IsDialogOpen = false;
        fixture.Workspace.IsBusy = false;
        await fixture.Coordinator.CheckAsync();
        Assert.Equal(2, fixture.Updates.Checks);
        Assert.Equal(1, fixture.Dialogs.Confirmations);
        Assert.Equal(["staging"], fixture.Launcher.Opened);
    }

    [Fact]
    public async Task AcceptedUpdateDoesNotSaveOrDownloadWhenWorkspaceBecomesBusy()
    {
        using var fixture = new Fixture();
        fixture.Edits.HasUnsavedChanges = true;
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Dialogs.ConfirmationAnswer = answer.Task;
        Task check = fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Dialogs.Confirmations);
        Assert.False(check.IsCompleted);

        fixture.Workspace.IsBusy = true;
        answer.SetResult(true);
        await check;

        Assert.Equal(0, fixture.Edits.Saves);
        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.Empty(fixture.Dialogs.Operations);
        Assert.Empty(fixture.Launcher.Opened);
    }

    [Fact]
    public async Task DisposalWhileSavingPendingChangesDoesNotStartDownload()
    {
        using var fixture = new Fixture();
        fixture.Edits.HasUnsavedChanges = true;
        var saved = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Edits.SaveCompletion = saved.Task;
        Task check = fixture.Coordinator.CheckAsync();
        Assert.Equal(1, fixture.Edits.Saves);
        Assert.False(check.IsCompleted);

        fixture.Coordinator.Dispose();
        saved.SetResult(true);
        await check;

        Assert.Equal(0, fixture.Updates.Downloads);
        Assert.Empty(fixture.Dialogs.Operations);
        Assert.Empty(fixture.Dialogs.Messages);
        Assert.Empty(fixture.Launcher.Opened);
    }

    [Fact]
    public async Task CompletedDownloadDiscardsStagingWhenAppBecomesBusy()
    {
        using var fixture = new Fixture();
        fixture.Updates.AfterDownload = () => fixture.Workspace.IsBusy = true;

        await fixture.Coordinator.CheckAsync();

        Assert.Equal(1, fixture.Updates.Downloads);
        Assert.Empty(fixture.Launcher.Opened);
        var message = Assert.Single(fixture.Dialogs.Messages);
        Assert.Equal("Update postponed", message.Title);
        Assert.Contains("Finish the current task", message.Message);
        Assert.Equal(["staging"], fixture.Updates.Discarded);
    }

    [Fact]
    public async Task PendingEditsCreatedDuringDownloadPostponeUpdateAndDiscardStaging()
    {
        using var fixture = new Fixture();
        fixture.Updates.AfterDownload = () => fixture.Edits.HasUnsavedChanges = true;
        await fixture.Coordinator.CheckAsync();
        Assert.Empty(fixture.Launcher.Opened);
        Assert.Equal(["staging"], fixture.Updates.Discarded);
        Assert.Equal("Update postponed", Assert.Single(fixture.Dialogs.Messages).Title);
    }

    [Fact]
    public async Task ConfirmationIncludesReleaseNotes()
    {
        using var fixture = new Fixture();
        fixture.Updates.Version = FakeUpdates.NewRelease() with { ReleaseNotes = "New features" };
        fixture.Dialogs.Accept = false;
        await fixture.Coordinator.CheckAsync();
        Assert.Contains("New features", fixture.Dialogs.ConfirmationMessage);
    }

    [Fact]
    public async Task UnbundledBuildDoesNotContactGitHubOrClaimToBeCurrent()
    {
        using var fixture = new Fixture();
        fixture.Updates.CanUpdate = false;
        await fixture.Coordinator.CheckAsync();
        Assert.Empty(fixture.Dialogs.Messages);
        await fixture.Coordinator.CheckAsync(showUpToDate: true);
        Assert.Equal("Portable build required", Assert.Single(fixture.Dialogs.Messages).Title);
        Assert.Equal(0, fixture.Updates.Checks);
    }

    private sealed class Fixture : IDisposable
    {
        public FakeUpdates Updates { get; } = new();
        public FakeDialogs Dialogs { get; } = new();
        public FakeLauncher Launcher { get; } = new();
        public FakeEdits Edits { get; } = new();
        public FakeDiagnostics Diagnostics { get; } = new();
        public FakeWorkspace Workspace { get; } = new();
        public AppUpdateCoordinator Coordinator { get; }
        public Fixture() => Coordinator = new(Updates, Workspace, Edits, Dialogs, Launcher, Diagnostics);
        public void Dispose()
        {
            Coordinator.Dispose();
            Dialogs.Dispose();
        }
    }

    private sealed class FakeUpdates : IApplicationUpdates
    {
        public bool CanUpdate { get; set; } = true;
        public AppUpdateRelease? Version { get; set; } = NewRelease();
        public static AppUpdateRelease NewRelease() => new(new Version(1, 5, 0, 0), new Uri("https://github.com/Boosterfrank/Neodash-Mod-Loader/releases/tag/v1.5.0"), new Uri("https://github.com/Boosterfrank/Neodash-Mod-Loader/releases/download/v1.5.0/Neodash-Mod-Loader-win-x64.exe"), 1, new string('a', 64));
        public Func<CancellationToken, Task<AppUpdateRelease?>>? Find { get; set; }
        public Exception? Error { get; set; }
        public Action? AfterDownload { get; set; }
        public int Checks { get; private set; }
        public int Downloads { get; private set; }
        public List<string> Discarded { get; } = [];
        public Task<AppUpdateRelease?> FindUpdateAsync(CancellationToken token = default) { Checks++; return Find?.Invoke(token) ?? Task.FromResult(Version); }
        public Task<string> DownloadAsync(AppUpdateRelease release, IProgress<OperationProgress>? progress = null, CancellationToken token = default)
        {
            Downloads++;
            if (Error is not null) throw Error;
            AfterDownload?.Invoke();
            return Task.FromResult("staging");
        }
        public Exception? DiscardError { get; set; }
        public void Discard(string stagingDirectory)
        {
            Discarded.Add(stagingDirectory);
            if (DiscardError is not null) throw DiscardError;
        }
    }

    private sealed class FakeDialogs : IUserDialogs, IDisposable
    {
        public CancellationTokenSource Cancellation { get; } = new();
        public bool IsDialogOpen { get; set; }
        public bool Accept { get; set; } = true;
        public Task<bool>? ConfirmationAnswer { get; set; }
        public int Confirmations { get; private set; }
        public string ConfirmationMessage { get; private set; } = "";
        public string ConfirmationButton { get; private set; } = "";
        public string? CancelOperation { get; set; }
        public List<string> Operations { get; } = [];
        public List<OperationProgress> Progress { get; } = [];
        public List<(string Title, string Message)> Messages { get; } = [];
        public Task ShowMessageAsync(string title, string message) { Messages.Add((title, message)); return Task.CompletedTask; }
        public Task<bool> ConfirmAsync(string title, string message, string primary = "Continue")
        {
            Confirmations++;
            ConfirmationMessage = message;
            ConfirmationButton = primary;
            return ConfirmationAnswer ?? Task.FromResult(Accept);
        }
        public Task<UnsavedChangesChoice> AskUnsavedChangesAsync(string message) => throw new NotSupportedException();
        public async Task<bool> RunAsync(string title, Func<IProgress<OperationProgress>, CancellationToken, Task> action, bool allowCancellation = true)
        {
            Operations.Add(title);
            if (CancelOperation == title) return false;
            try { await action(new InlineProgress(Progress.Add), Cancellation.Token); return !Cancellation.IsCancellationRequested; }
            catch (OperationCanceledException) when (Cancellation.IsCancellationRequested) { return false; }
            catch (Exception ex) { await ShowMessageAsync(title + " failed", ex.Message); return false; }
        }
        public void Dispose() => Cancellation.Dispose();
    }

    private sealed class InlineProgress(Action<OperationProgress> action) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value) => action(value);
    }

    private sealed class FakeLauncher : IUpdateLauncher
    {
        public bool Accept { get; set; } = true;
        public Exception? Error { get; set; }
        public List<string> Opened { get; } = [];
        public Task<bool> StartUpdateAsync(string path, string sha256, CancellationToken token)
        {
            if (Error is not null) throw Error;
            Opened.Add(path); return Task.FromResult(Accept);
        }
    }

    private sealed class FakeEdits : IModEditSession
    {
        public bool HasUnsavedChanges { get; set; }
        public bool SaveResult { get; set; } = true;
        public Task<bool>? SaveCompletion { get; set; }
        public int Saves { get; private set; }
        public IReadOnlyList<EditableMod> Mods => [];
        public void StageEnabled(IEnumerable<EditableMod> mods, bool enabled) => throw new NotSupportedException();
        public event EventHandler? Changed { add { /* No background notifications in this fake. */ } remove { /* No subscriptions to retain. */ } }
        public void Reload() => throw new NotSupportedException();
        public void Discard() => throw new NotSupportedException();
        public async Task<bool> SaveAsync()
        {
            Saves++;
            bool saved = SaveCompletion is null ? SaveResult : await SaveCompletion;
            if (saved) HasUnsavedChanges = false;
            return saved;
        }
    }

    private sealed class FakeDiagnostics : IAppDiagnostics
    {
        public Version Version => new(1, 4);
        public string? CommitHash => null;
        public List<Exception?> Errors { get; } = [];
        public void Log(string message, Exception? exception = null) => Errors.Add(exception);
        public void LogCrash(Exception exception) => throw new NotSupportedException();
        public string GetLocation(string name) => throw new NotSupportedException();
        public bool CanOpenLocation(string name) => throw new NotSupportedException();
    }

    private sealed class FakeWorkspace : IModWorkspace
    {
        public bool IsBusy { get; set; }
        public event EventHandler? Changed { add { /* No workspace events for update tests. */ } remove { /* No subscriptions to retain. */ } }
        public IReadOnlyList<InstalledModState> GetInstalledMods() => throw new NotSupportedException();
        public string GetModFolder(string name) => throw new NotSupportedException();
        public string? GetLuaScriptFolder(string name) => throw new NotSupportedException();
        public int MaxLuaModNameLength => 64;
        public string? ValidateLuaModName(string? name) => throw new NotSupportedException();
        public string GetEntryPoint(string name, bool enabled) => throw new NotSupportedException();
        public IReadOnlyList<string> GetOwnedFolders(string name) => throw new NotSupportedException();
        public void ValidateEdits() => throw new NotSupportedException();
        public void ApplyChanges(IReadOnlyDictionary<string, bool> changes) => throw new NotSupportedException();
        public Task ImportZipAsync(string path, IProgress<OperationProgress>? progress = null, CancellationToken token = default) => throw new NotSupportedException();
        public Task ImportFolderAsync(string path, IProgress<OperationProgress>? progress = null, CancellationToken token = default) => throw new NotSupportedException();
        public Task CreateLuaModAsync(string name, IProgress<OperationProgress>? progress = null, CancellationToken token = default) => throw new NotSupportedException();
        public Task UninstallAsync(string name) => throw new NotSupportedException();
        public Task RepairAsync(string name, IProgress<OperationProgress>? progress = null, CancellationToken token = default) => throw new NotSupportedException();
        public Task RestoreAsync(string name) => throw new NotSupportedException();
    }
}
