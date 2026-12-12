using System.Net;
using System.Security.Cryptography;
using System.Text;
using Neodash_Mod_Loader.Core.Updates;
using Xunit;

namespace Neodash.ModLoader.Integration;

public sealed class GitHubAppUpdatesTests
{
    private const string Asset = "Neodash-Mod-Loader-win-x64.exe";
    private const string BaseUrl = "https://github.com/Boosterfrank/Neodash-Mod-Loader/releases/download/v2.0.0/";
    private static readonly byte[] Package = "portable package"u8.ToArray();
    private static readonly string Digest = Convert.ToHexString(SHA256.HashData(Package));

    [Fact]
    public async Task EquivalentInstalledVersionsDoNotOfferTheSameReleaseAgain()
    {
        using var http = Client(_ => Json(Release()));
        var updates = new GitHubAppUpdates(http);
        var token = TestContext.Current.CancellationToken;

        Assert.Null(await updates.GetLatestAsync(new Version(2, 0), "x64", token));
        Assert.Null(await updates.GetLatestAsync(new Version(2, 0, 0), "x64", token));
        Assert.NotNull(await updates.GetLatestAsync(new Version(1, 9, 9), "x64", token));
    }

    [Fact]
    public async Task ValidReleaseIsBoundToDownloadedBytesAndNotes()
    {
        using var http = Client(request => request.RequestUri!.Host == "api.github.com"
            ? Json(Release()) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Package) });
        var updates = new GitHubAppUpdates(http);
        var release = Assert.IsType<AppUpdateRelease>(await updates.GetLatestAsync(new Version(1, 0), "x64", TestContext.Current.CancellationToken));
        Assert.Equal("Changes", release.ReleaseNotes);
        using var output = new MemoryStream();
        await updates.DownloadAsync(release, "x64", output, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(Package, output.ToArray());
    }

    [Fact]
    public async Task UnpublishedRepositoryAndInstalledOrOlderReleasesOfferNoUpdate()
    {
        using var missing = Client(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var current = Client(_ => Json(Release()));
        var token = TestContext.Current.CancellationToken;
        Assert.Null(await new GitHubAppUpdates(missing).GetLatestAsync(new Version(1, 0), "x64", token));
        var updates = new GitHubAppUpdates(current);
        Assert.Null(await updates.GetLatestAsync(new Version(2, 0, 0, 0), "x64", token));
        Assert.Null(await updates.GetLatestAsync(new Version(2, 1, 0, 0), "x64", token));
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("prerelease")]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    public async Task IgnoresUnstableOrAmbiguousReleases(string scenario)
    {
        var release = System.Text.Json.Nodes.JsonNode.Parse(Release())!;
        var assets = release["assets"]!.AsArray();
        switch (scenario)
        {
            case "duplicate": assets.Add(assets[0]!.DeepClone()); break;
            case "foreign": assets[0]!["browser_download_url"] = "https://example.com/" + Asset; break;
            default: release[scenario] = true; break;
        }
        using var http = Client(_ => Json(release.ToJsonString()));
        Assert.Null(await new GitHubAppUpdates(http).GetLatestAsync(new Version(1, 0), "x64", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("v02.0.0", "uploaded", "sha256", Asset)]
    [InlineData("v2.0.0-beta", "uploaded", "sha256", Asset)]
    [InlineData("v2.0.0", "new", "sha256", Asset)]
    [InlineData("v2.0.0", "uploaded", "md5", Asset)]
    [InlineData("v2.0.0", "uploaded", "sha256", "other.exe")]
    public async Task RejectsInvalidReleaseMetadata(string tag, string state, string algorithm, string asset)
    {
        using var http = Client(_ => Json(Release(tag, state, algorithm, asset)));
        Assert.Null(await new GitHubAppUpdates(http).GetLatestAsync(new Version(1, 0), "x64", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RejectsUnexpectedRedirectBeforeSendingAnotherRequest()
    {
        int requests = 0;
        using var http = Client(_ =>
        {
            requests++;
            var response = new HttpResponseMessage(HttpStatusCode.Found);
            response.Headers.Location = new Uri("https://example.com/package");
            return response;
        });
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => new GitHubAppUpdates(http).DownloadAsync(ValidRelease(), "x64", output, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task RejectsAlteredContentEvenWhenSizeMatches()
    {
        byte[] altered = (byte[])Package.Clone();
        altered[0] ^= 1;
        using var http = Client(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(altered) });
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => new GitHubAppUpdates(http).DownloadAsync(ValidRelease(), "x64", output, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RejectsTruncatedContentAndCancellation()
    {
        using var http = Client(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Package[..^1]) });
        using var output = new MemoryStream();
        var updates = new GitHubAppUpdates(http);
        await Assert.ThrowsAsync<InvalidDataException>(() => updates.DownloadAsync(ValidRelease(), "x64", output, cancellationToken: TestContext.Current.CancellationToken));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => updates.DownloadAsync(ValidRelease(), "x64", output, cancellationToken: cancelled.Token));
    }

    private static AppUpdateRelease ValidRelease() => new(new Version(2, 0, 0, 0), new Uri("https://github.com/Boosterfrank/Neodash-Mod-Loader/releases/tag/v2.0.0"), new Uri(BaseUrl + Asset), Package.Length, Digest);
    private static string Release(string tag = "v2.0.0", string state = "uploaded", string algorithm = "sha256", string asset = Asset) =>
        $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":false,"body":"Changes","assets":[{"name":"{{asset}}","state":"{{state}}","size":{{Package.Length}},"digest":"{{algorithm}}:{{Digest}}","browser_download_url":"{{BaseUrl + asset}}"}]}""";
    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    private static HttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond) => new(new Handler(respond));
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request));
        }
    }
}
