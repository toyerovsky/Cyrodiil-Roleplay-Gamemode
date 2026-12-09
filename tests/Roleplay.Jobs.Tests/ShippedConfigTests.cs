using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Roleplay.Jobs.Server;

namespace Roleplay.Jobs.Tests;

public sealed class ShippedConfigTests
{
    // The SDK's ModConfigReader options: an unknown key is an error, so a typo in config.json fails here, not on a server
    private static readonly JsonSerializerOptions SdkConfigOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    [Fact]
    public void The_shipped_config_parses_and_matches_the_defaults()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config.json"));

        var shipped = JsonSerializer.Deserialize<JobsConfig>(json, SdkConfigOptions)!;

        Assert.Equal(JsonSerializer.Serialize(new JobsConfig()), JsonSerializer.Serialize(shipped));
    }

    // Servers keep their config across updates, and one written before giving on joining went still lists giveOnJoin.
    [Fact]
    public void A_config_that_still_lists_items_to_give_on_joining_loads()
    {
        const string written = """{ "woodcutting": { "giveOnJoin": [ "custom:test.barrel" ] } }""";

        var config = JsonSerializer.Deserialize<JobsConfig>(written, SdkConfigOptions)!;

        Assert.Equal(["custom:test.barrel"], config.Woodcutting.GiveOnJoin);
    }
}
