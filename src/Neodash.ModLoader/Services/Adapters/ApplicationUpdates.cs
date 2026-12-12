using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Neodash_Mod_Loader.Core.Updates;
using Neodash_Mod_Loader.Models;
using Neodash_Mod_Loader.Services;

namespace Neodash_Mod_Loader.Services.Core;

public sealed class ApplicationUpdates(IAppDiagnostics diagnostics) : IApplicationUpdates
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };
    private static readonly GitHubAppUpdates Releases = new(Client);

    public bool CanUpdate => FindPortableExecutable() is not null;

    public async Task<AppUpdateRelease?> FindUpdateAsync(CancellationToken token = default)
    {
        if (!CanUpdate) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        return await Releases.GetLatestAsync(diagnostics.Version, "x64", timeout.Token);
    }

    public async Task<string> DownloadAsync(AppUpdateRelease release, IProgress<OperationProgress>? progress = null, CancellationToken token = default)
    {
        string executable = FindPortableExecutable() ?? throw new InvalidOperationException("Updates require the portable Neodash Mod Loader release.");
        if (release.Version <= diagnostics.Version) throw new InvalidOperationException("This update is already installed.");
        string directory = PortableUpdateWorker.CreateStagingDirectory(executable);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(15));
            string path = Path.Combine(directory, PortableUpdateWorker.PackageFileName);
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.Asynchronous))
            {
                await Releases.DownloadAsync(release, "x64", file, progress, timeout.Token);
            }
            timeout.Token.ThrowIfCancellationRequested();
            if (!MatchesVersion(path, release.Version))
                throw new InvalidDataException("The update executable does not match the advertised release version.");
            return directory;
        }
        catch
        {
            PortableUpdateWorker.DiscardStagingDirectory(directory);
            throw;
        }
    }

    public void Discard(string stagingDirectory) => PortableUpdateWorker.DiscardStagingDirectory(stagingDirectory);

    private static string? FindPortableExecutable()
    {
        var assembly = typeof(ApplicationUpdates).Assembly;
        // WinUI extracts the single-file bundle to a different directory. Reject an unbundled bin/ apphost.
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64 || Environment.ProcessPath is not { } path ||
            string.Equals(Path.GetDirectoryName(assembly.Location), Path.GetDirectoryName(path), StringComparison.OrdinalIgnoreCase) ||
            assembly.GetName().Version is not { } version ||
            !assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Any(a => a is { Key: "NeodashDistribution", Value: "Portable" })) return null;
        try { return MatchesVersion(path, version) ? path : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static bool MatchesVersion(string path, Version version)
    {
        var metadata = FileVersionInfo.GetVersionInfo(path);
        return metadata.ProductName == "Neodash Mod Loader" && Version.TryParse(metadata.FileVersion, out var actual) && actual == version;
    }
}
