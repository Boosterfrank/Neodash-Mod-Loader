// Adapted from Molly, Copyright (c) 2026 ShadowNineX, MIT license.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Neodash_Mod_Loader.Models;

namespace Neodash_Mod_Loader.Core.Updates;

public sealed class GitHubAppUpdates(HttpClient httpClient)
{
    private const string Repository = "Boosterfrank/Neodash-Mod-Loader";
    public const string PortableAsset = "Neodash-Mod-Loader-win-x64.exe";
    private const long MaximumPackageSize = DownloadTransfer.MaximumBytes;
    private const long MaximumReleaseSize = 1024 * 1024;
    private static readonly Uri LatestRelease = new($"https://api.github.com/repos/{Repository}/releases/latest");

    public async Task<AppUpdateRelease?> GetLatestAsync(
        Version installedVersion,
        string architecture,
        CancellationToken cancellationToken = default)
    {
        string assetName = AssetName(architecture);
        using var request = Get(LatestRelease);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(MaximumReleaseSize, cancellationToken);
        var release = await response.Content.ReadFromJsonAsync(UpdateJsonContext.Default.GitHubRelease, cancellationToken);
        if (release is not { Draft: false, Prerelease: false, Tag: { } tag, Assets: { } assets } ||
            ParseTag(tag) is not { } version)
        {
            return null;
        }

        // Version uses -1 for omitted components, whereas release tags imply zero.
        var installed = new Version(installedVersion.Major, installedVersion.Minor,
            Math.Max(installedVersion.Build, 0), Math.Max(installedVersion.Revision, 0));
        if (version <= installed)
        {
            return null;
        }

        var matches = assets.Where(asset => string.Equals(asset?.Name, assetName, StringComparison.Ordinal)).Take(2).ToArray();
        if (matches is not [GitHubAsset { State: "uploaded", Size: > 0 and <= MaximumPackageSize } asset] ||
            !TryGetSha256(asset.Digest, out string sha256))
        {
            return null;
        }

        var assetUri = ExpectedAssetUri(tag, assetName);
        if (!string.Equals(asset.DownloadUrl, assetUri.AbsoluteUri, StringComparison.Ordinal))
        {
            return null;
        }

        return new AppUpdateRelease(version, new Uri($"https://github.com/{Repository}/releases/tag/{tag}"), assetUri, asset.Size, sha256)
        {
            ReleaseNotes = release.Body,
        };
    }

    public async Task DownloadAsync(
        AppUpdateRelease release,
        string architecture,
        Stream destination,
        IProgress<OperationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string tag = $"v{release.Version.ToString(3)}";
        var expectedUri = ExpectedAssetUri(tag, AssetName(architecture));
        if (ParseTag(tag) != release.Version || release.AssetUri != expectedUri ||
            release.Size is <= 0 or > MaximumPackageSize || !IsSha256(release.Sha256))
        {
            throw new InvalidDataException("This release has invalid update package metadata.");
        }

        using var response = await GetReleaseAssetAsync(expectedUri, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != release.Size)
        {
            throw new InvalidDataException("The update package size does not match the release.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await DownloadTransfer.CopyAndVerifyAsync(source, destination, release.Size, release.Sha256, progress, cancellationToken);
    }

    private async Task<HttpResponseMessage> GetReleaseAssetAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var request = Get(uri);
        var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect or HttpStatusCode.SeeOther))
        {
            return response;
        }

        using (response)
        {
            if (response.Headers.Location is not { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0 } location ||
                location.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
            {
                throw new InvalidDataException("GitHub redirected the update to an unexpected download host.");
            }

            using var redirected = Get(location);
            return await httpClient.SendAsync(redirected, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
    }

    private static HttpRequestMessage Get(Uri uri)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd("Neodash-Mod-Loader-App-Updates");
        return request;
    }

    private static string AssetName(string architecture) => architecture == "x64"
        ? PortableAsset
        : throw new ArgumentOutOfRangeException(nameof(architecture), "This package architecture cannot be updated.");

    private static Uri ExpectedAssetUri(string tag, string assetName) =>
        new($"https://github.com/{Repository}/releases/download/{tag}/{assetName}");

    private static Version? ParseTag(string tag)
    {
        if (tag.Length is < 6 or > 18 || tag[0] != 'v' ||
            !Version.TryParse(tag.AsSpan(1), out var version) || version.Build < 0 || version.Revision >= 0 ||
            version.Major > ushort.MaxValue || version.Minor > ushort.MaxValue || version.Build > ushort.MaxValue ||
            tag != $"v{version.ToString(3)}")
        {
            return null;
        }

        return new Version(version.Major, version.Minor, version.Build, 0);
    }

    private static bool TryGetSha256(string? digest, out string sha256)
    {
        sha256 = digest is not null && digest.StartsWith("sha256:", StringComparison.Ordinal) ? digest[7..] : "";
        return IsSha256(sha256);
    }

    private static bool IsSha256(string hash) => hash.Length == 64 && hash.All(char.IsAsciiHexDigit);
}
