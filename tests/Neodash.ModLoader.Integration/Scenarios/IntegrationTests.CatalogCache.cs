using System.Net;
using System.Text.Json;
using Neodash_Mod_Loader;
using static Neodash.ModLoader.Integration.TestFixtures;

namespace Neodash.ModLoader.Integration;

public sealed partial class IntegrationTests
{
    private const string SavedCatalog = """{"mods":[{"name":"Clock","version":"1","downloadURL":"https://example.invalid/clock.zip"}]}""";
    private const string EmptyCatalog = """{"mods":[]}""";
    private static string CatalogPath => Path.Combine(AppStorage.DirectoryPath, "mod-library.json");

    private static async Task InvalidCatalogFallback(string scratch)
    {
        var handler = new CatalogHandler { Body = SavedCatalog };
        using var client = new HttpClient(handler);
        var library = new ModLibraryCache(client);
        var original = await library.LoadAsync();
        Assert(!original.IsCached && original.Mods!.Single().Name == "Clock", "successful refresh shows the live listing");
        byte[] before = await File.ReadAllBytesAsync(CatalogPath);

        foreach (string invalid in new[] { "<html>Offline</html>", "null", "{}", """{"mods":[null]}""", SavedCatalog.Replace("https://", "http://") })
        {
            handler.Body = invalid;
            var fallback = await library.LoadAsync();
            Assert(fallback.IsCached && fallback.Mods!.Single().Name == "Clock", "invalid listings fall back to the last validated copy");
            Assert((await File.ReadAllBytesAsync(CatalogPath)).SequenceEqual(before), "a bad refresh cannot replace a known-good catalog");
        }

        handler.Body = EmptyCatalog;
        var empty = await library.LoadAsync();
        Assert(!empty.IsCached && empty.Mods!.Count == 0, "a genuinely empty listing replaces stale entries");
        Assert(await File.ReadAllTextAsync(CatalogPath) == EmptyCatalog, "a successful refresh updates the cache");
    }

    private static async Task UnavailableCatalogFallback(string scratch)
    {
        using var client = new HttpClient(new CatalogHandler { Status = HttpStatusCode.ServiceUnavailable });
        var library = new ModLibraryCache(client);
        await AssertThrowsAsync<HttpRequestException>(() => library.LoadAsync(), "offline without a cache must surface the network failure");
        await File.WriteAllTextAsync(CatalogPath, """{"mods":[null]}""");
        await AssertThrowsAsync<JsonException>(() => library.LoadAsync(), "cached listings require the same validation as the remote response");
        await File.WriteAllTextAsync(CatalogPath, SavedCatalog);
        var cached = await library.LoadAsync();
        Assert(cached.IsCached && cached.Mods!.Single().Version == "1", "offline listings identify the cached version");
    }

    private static async Task CancelledCatalogRefresh(string scratch)
    {
        await File.WriteAllTextAsync(CatalogPath, SavedCatalog);
        using var cancelled = new CancellationTokenSource();
        using var client = new HttpClient(new CatalogHandler { Body = EmptyCatalog, BeforeReturn = cancelled.Cancel });
        var library = new ModLibraryCache(client);

        await AssertThrowsAsync<OperationCanceledException>(() => library.LoadAsync(cancelled.Token), "cancelled refresh does not return stale results");
        Assert(await File.ReadAllTextAsync(CatalogPath) == SavedCatalog, "cancelled refresh leaves the previous listing untouched");
    }

    private static async Task CatalogCacheWriteFailure(string scratch)
    {
        await File.WriteAllTextAsync(CatalogPath, EmptyCatalog);
        using var client = new HttpClient(new CatalogHandler { Body = SavedCatalog });
        var library = new ModLibraryCache(client);
        AppStorage.FailWritePath = CatalogPath;
        try
        {
            var result = await library.LoadAsync();
            Assert(!result.IsCached && result.Mods!.Single().Name == "Clock", "a failed cache write still returns the valid online listing");
            Assert(await File.ReadAllTextAsync(CatalogPath) == EmptyCatalog, "previous cache survives a write failure");
        }
        finally { AppStorage.FailWritePath = null; }
    }

    private sealed class CatalogHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public string Body { get; set; } = string.Empty;
        public Action? BeforeReturn { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            BeforeReturn?.Invoke();
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
        }
    }
}
