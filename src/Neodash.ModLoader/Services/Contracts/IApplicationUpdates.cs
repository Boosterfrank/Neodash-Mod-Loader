using Neodash_Mod_Loader.Core.Updates;
using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Services;

public interface IApplicationUpdates
{
    bool CanUpdate { get; }
    Task<AppUpdateRelease?> FindUpdateAsync(CancellationToken token = default);
    Task<string> DownloadAsync(AppUpdateRelease release, IProgress<OperationProgress>? progress = null, CancellationToken token = default);
    void Discard(string stagingDirectory);
}
