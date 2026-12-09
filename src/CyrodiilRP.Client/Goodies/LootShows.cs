using System.Numerics;
using CyrodiilRP.Common.Goodies;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// The show of a goodie box or a delve chest at a point, by the rarest prize: the game's own Restoration and Mysticism
// bursts, growing with the rarity, and for a legendary prize a beam into the sky. Every player near is told by the
// server and plays it on their own game.
[Service]
internal sealed partial class LootShows(RpcHandlers rpc, IVisualEffects effects, ISounds sounds, ILogger logger)
{
    private const string Effects = "/Game/Art/FX/";
    private const string CommonBurst = Effects + "Magic/Restoration/NS_Spell_Restore_AreaEffect_Small.NS_Spell_Restore_AreaEffect_Small";
    private const string UncommonBurst = Effects + "Magic/Restoration/NS_Spell_Restore_Casting_OnTarget.NS_Spell_Restore_Casting_OnTarget";
    private const string RareBurst = Effects + "Magic/Mysticism/NS_Spell_Reflect_AreaEffect_Medium.NS_Spell_Reflect_AreaEffect_Medium";
    private const string LegendaryBurst = Effects + "Magic/Mysticism/NS_Spell_Reflect_AreaEffect_Giant.NS_Spell_Reflect_AreaEffect_Giant";
    // A white-blue beam from the ground into the sky. It loops, so it is stopped after its seconds.
    private const string LegendaryBeam = Effects + "Quest/NS_SE13JygaFX01_Forward.NS_SE13JygaFX01_Forward";
    // The quest-completed fanfare, 2.4 s.
    private const string Fanfare = "/Game/WwiseAudio/Interface/Other/Redesign/ui_quest_completed.ui_quest_completed";

    private const float BurstSeconds = 4f;
    private const float BeamSeconds = 3f;
    private const float Scale = 1f;

    // A burst that flies from a point is drawn at the chest; a ring that spreads on the ground at the feet.
    private static readonly Vector3 ChestHeight = new(0f, 0f, 90f);

    private void Start() => rpc.LootShown += Play;

    private void Stop() => rpc.LootShown -= Play;

    private void Play(Vector3 at, string rarityName)
    {
        if (!Enum.TryParse<GoodieRarity>(rarityName, out var rarity) || !Enum.IsDefined(rarity))
        {
            logger.LogWarning("[CyrodiilRP] The server asked for a loot show of rarity '{Rarity}', which this client does not know.", rarityName);
            return;
        }

        switch (rarity)
        {
            case GoodieRarity.Common:
                effects.Play(CommonBurst, at, Vector3.Zero, Scale, BurstSeconds);
                break;
            case GoodieRarity.Uncommon:
                effects.Play(UncommonBurst, at + ChestHeight, Vector3.Zero, Scale, BurstSeconds);
                break;
            case GoodieRarity.Rare:
                effects.Play(RareBurst, at, Vector3.Zero, Scale, BurstSeconds);
                sounds.PlayAt(Fanfare, at);
                break;
            case GoodieRarity.Legendary:
                effects.Play(LegendaryBurst, at, Vector3.Zero, Scale, BurstSeconds);
                effects.Play(LegendaryBeam, at, Vector3.Zero, Scale, BeamSeconds);
                sounds.PlayAt(Fanfare, at);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(rarityName), rarity, "A rarity no show is made for.");
        }
    }
}
