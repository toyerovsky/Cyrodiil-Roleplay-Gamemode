using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CyrodiilRP.Server.Admin;

namespace CyrodiilRP.Server.Dungeons;

internal static class DelveLoots
{
    public const string Resource = "delve-loot.json";

    // Read as the server reads its config: a generated reader sets every init-only property it does not find to its
    // type's default, which would put a line without "level" at level 0.
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    public static DelveLoot Shipped { get; } = Load(EmbeddedData.Read(Resource));

    public static DelveLoot Load(string json) =>
        JsonSerializer.Deserialize<DelveLoot>(json, Options) ?? throw new FormatException("The delve loot is empty.");
}
