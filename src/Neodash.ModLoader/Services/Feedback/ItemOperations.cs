using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;

/// <summary>Runs a sequence with consistent item progress and cancellation between items.</summary>
public static class ItemOperations
{
    public static async Task RunAsync<T>(IReadOnlyList<T> items, IProgress<OperationProgress> progress, CancellationToken token, Func<T, string> name, Func<T, IProgress<OperationProgress>, CancellationToken, Task> action)
    {
        for (int index = 0; index < items.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            T item = items[index];
            var itemProgress = new ItemOperationProgress(progress, name(item), index, items.Count);
            itemProgress.Report(new("Starting…"));
            await action(item, itemProgress, token);
            itemProgress.Report(new("Installed", 100));
        }
    }
}
