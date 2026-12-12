using Neodash_Mod_Loader.Core.Updates;

namespace Neodash_Mod_Loader.Services;

public sealed class AppUpdateCoordinator(IApplicationUpdates updates, IModWorkspace workspace, IModEditSession edits,
    IUserDialogs dialogs, IUpdateLauncher launcher, IAppDiagnostics diagnostics) : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private bool _checking;
    private bool _disposed;
    private bool IsBlocked => _disposed || workspace.IsBusy || dialogs.IsDialogOpen;

    public async Task CheckAsync(bool showUpToDate = false)
    {
        if (_checking || IsBlocked) return;
        if (!updates.CanUpdate)
        {
            if (showUpToDate)
                await dialogs.ShowMessageAsync("Portable build required", "Run the single EXE from GitHub Releases to use automatic updates.");
            return;
        }

        _checking = true;
        bool userAccepted = false;
        string? stagingDirectory = null;
        CancellationToken lifetime = _lifetime.Token;
        try
        {
            var result = await FindUpdateAsync(showUpToDate, lifetime);
            if (IsBlocked || !result.Completed) return;
            if (result.Release is not { } release)
            {
                if (showUpToDate)
                    await dialogs.ShowMessageAsync("No update available", "No update is available for this portable installation.");
                return;
            }
            string notes = string.IsNullOrWhiteSpace(release.ReleaseNotes) ? "" : "\n\nRelease notes:\n" +
                (release.ReleaseNotes.Length > 4000 ? release.ReleaseNotes[..4000] + "…" : release.ReleaseNotes);
            bool offerSave = edits.HasUnsavedChanges;
            string question = offerSave
                ? "Save your mod changes, download the update and restart?"
                : "Download and restart to install it?";
            userAccepted = await dialogs.ConfirmAsync("Update available",
                $"Version {release.Version.ToString(3)} is available. {question}{notes}",
                offerSave ? "Save and download" : "Download update");
            if (!userAccepted || IsBlocked) return;
            if (offerSave && edits.HasUnsavedChanges && !await edits.SaveAsync()) return;
            if (IsBlocked) return;
            if (edits.HasUnsavedChanges)
            {
                await ShowPostponedAsync();
                return;
            }
            bool success = await new DialogOperation(dialogs, "Download application update").RunAsync(async (progress, token) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime);
                stagingDirectory = await updates.DownloadAsync(release, progress, linked.Token);
                linked.Token.ThrowIfCancellationRequested();
                progress.Report(new("Download complete — preparing update…", 100));
            });
            if (!_disposed && success && stagingDirectory is not null)
            {
                if (IsBlocked || edits.HasUnsavedChanges)
                    await ShowPostponedAsync();
                else if (await launcher.StartUpdateAsync(stagingDirectory, release.Sha256, lifetime))
                    stagingDirectory = null;
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            diagnostics.Log("Application update check failed.", ex);
            if (!_disposed && (showUpToDate || userAccepted))
                await dialogs.ShowMessageAsync("Application update failed", ex.Message);
        }
        finally
        {
            _checking = false;
            if (stagingDirectory is not null)
            {
                try { updates.Discard(stagingDirectory); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    diagnostics.Log("Could not remove the staged application update.", ex);
                }
            }
        }
    }

    private Task ShowPostponedAsync() => dialogs.ShowMessageAsync("Update postponed",
        "Finish the current task and save any pending changes, then check for updates again.");

    private async Task<(bool Completed, AppUpdateRelease? Release)> FindUpdateAsync(bool showProgress, CancellationToken lifetime)
    {
        if (!showProgress) return (true, await updates.FindUpdateAsync(lifetime));
        AppUpdateRelease? release = null;
        bool success = await new DialogOperation(dialogs, "Check for application updates").RunAsync(async (progress, token) =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime);
            progress.Report(new("Checking for updates…"));
            release = await updates.FindUpdateAsync(linked.Token);
        });
        return (success, release);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
