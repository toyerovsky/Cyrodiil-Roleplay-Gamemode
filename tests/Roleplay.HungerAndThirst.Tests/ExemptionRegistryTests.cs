using LiteNetLib.Utils;
using ReadyM.Api.Idents;
using ReadyM.Api.Serialization;
using Roleplay.HungerAndThirst.Server;

namespace Roleplay.HungerAndThirst.Tests;

public class ExemptionRegistryTests
{
    private const string Duty = "CyrodiilRP.Duty";
    private const string Jail = "Prison.Cell";

    private static readonly PlayerId Ann = MakePlayer(1);
    private static readonly PlayerId Bob = MakePlayer(2);

    [Fact]
    public void A_player_is_exempt_from_the_first_hold_to_the_last_release()
    {
        ExemptionRegistry registry = new();

        Assert.True(registry.Add(Ann, Duty));
        Assert.False(registry.Add(Ann, Jail));
        Assert.True(registry.Contains(Ann));
        Assert.False(registry.Contains(Bob));

        Assert.False(registry.Remove(Ann, Duty));
        Assert.True(registry.Contains(Ann));
        Assert.True(registry.Remove(Ann, Jail));
        Assert.False(registry.Contains(Ann));
        Assert.Empty(registry.Players);
    }

    [Fact]
    public void Only_a_holder_releases_its_own_hold()
    {
        ExemptionRegistry registry = new();
        registry.Add(Ann, Duty);

        Assert.False(registry.Remove(Ann, Jail));
        Assert.False(registry.Remove(Bob, Duty));
        Assert.Equal([Ann], registry.Players);
    }

    [Fact]
    public void Holding_twice_needs_one_release()
    {
        ExemptionRegistry registry = new();
        registry.Add(Ann, Duty);
        registry.Add(Ann, Duty);

        Assert.True(registry.Remove(Ann, Duty));
    }

    [Fact]
    public void A_player_who_leaves_is_forgotten_with_every_hold()
    {
        ExemptionRegistry registry = new();
        registry.Add(Ann, Duty);
        registry.Add(Ann, Jail);

        registry.Forget(Ann);

        Assert.False(registry.Contains(Ann));
    }

    [Fact]
    public void A_hold_names_its_holder()
    {
        ExemptionRegistry registry = new();

        Assert.ThrowsAny<ArgumentException>(() => registry.Add(Ann, " "));
        Assert.ThrowsAny<ArgumentException>(() => registry.Remove(Ann, ""));
    }

    // The SDK keeps PlayerId's constructor to itself: an id is made the way the network reads one.
    private static PlayerId MakePlayer(ushort raw)
    {
        NetDataWriter writer = new();
        new VarUShort(raw).Serialize(writer);
        PlayerId player = default;
        player.Deserialize(new NetDataReader(writer));
        return player;
    }
}
