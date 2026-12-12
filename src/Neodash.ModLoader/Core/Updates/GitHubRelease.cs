using System.Text.Json.Serialization;

namespace Neodash_Mod_Loader.Core.Updates;

internal sealed record GitHubRelease(
    [property: JsonPropertyName("tag_name")] string? Tag,
    [property: JsonPropertyName("draft")] bool? Draft,
    [property: JsonPropertyName("prerelease")] bool? Prerelease,
    [property: JsonPropertyName("assets")] GitHubAsset?[]? Assets,
    [property: JsonPropertyName("body")] string? Body);
