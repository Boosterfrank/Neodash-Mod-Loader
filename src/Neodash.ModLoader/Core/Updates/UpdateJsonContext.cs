using System.Text.Json.Serialization;

namespace Neodash_Mod_Loader.Core.Updates;

[JsonSerializable(typeof(GitHubRelease))]
internal sealed partial class UpdateJsonContext : JsonSerializerContext;
