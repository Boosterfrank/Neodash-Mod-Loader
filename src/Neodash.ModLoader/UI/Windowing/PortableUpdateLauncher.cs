using Microsoft.UI.Xaml;
using Neodash_Mod_Loader.Core.Updates;

namespace Neodash_Mod_Loader.Services;

public sealed class PortableUpdateLauncher(IUserDialogs dialogs) : IUpdateLauncher
{
    public async Task<bool> StartUpdateAsync(string stagingDirectory, string sha256, CancellationToken token)
    {
        // Keep edits and window close blocked until the worker has pinned the parent process.
        bool started = await new DialogOperation(dialogs, "Restart the mod loader")
            .WithoutCancellation()
            .RunAsync((progress, _) =>
            {
                progress.Report(new("Preparing the verified update…"));
                return PortableUpdateWorker.StartAsync(stagingDirectory, sha256, token);
            });
        if (started) Application.Current.Exit();
        return started;
    }
}
