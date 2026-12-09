using System.Numerics;
using CyrodiilRP.Common.Goodies;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// The reward chest of the run this player is in: a glow over it by its tier (a soft blue haze, a violet glow of
// sparks and rays, a golden orb in a cloud of motes) and its crosshair reading its name ("Dungeon Chest" and the like),
// from when the chest stands until the player took their share or left. The crosshair is renamed by base form, so every
// container of that kind in the player's game reads so meanwhile. One chest at a time; a load takes the haze with its
// world, and the server sends it again when the player is back inside.
[Service]
internal sealed partial class DelveMarks(RpcHandlers rpc, IVisualEffects effects, ICrosshair crosshair, ILogger logger)
{
    private const string StandardGlow = "/Game/Art/FX/Environment/NS_Dynamic_GlowingArwelkyCluster_02.NS_Dynamic_GlowingArwelkyCluster_02";
    private const string EpicGlow = "/Game/Art/FX/Environment/NS_Static_FocusCristal.NS_Static_FocusCristal";
    private const string LegendaryGlow = "/Game/Art/FX/Character/NS_Willothewisp_Idle.NS_Willothewisp_Idle";
    private const float Scale = 1f;

    private static readonly Vector3 OverTheLid = new(0f, 0f, 40f);

    private VisualEffectHandle _shown = VisualEffectHandle.None;

    // The base form renamed, 0 for none.
    private uint _renamed;

    private void Start() => rpc.DelveMarked += Show;

    private void Stop()
    {
        rpc.DelveMarked -= Show;
        Clear();
    }

    private void Show(Vector3 chest, string markName, string tierName, uint chestBase, string name)
    {
        if (!Enum.TryParse<DelveMark>(markName, out var mark) || !Enum.IsDefined(mark)
            || !Enum.TryParse<DelveTier>(tierName, out var tier) || !Enum.IsDefined(tier))
        {
            logger.LogWarning("[CyrodiilRP] The server marked a delve chest as '{Mark}' of tier '{Tier}', which this client does not know.", markName, tierName);
            return;
        }

        Clear();
        switch (mark)
        {
            case DelveMark.Open:
                _shown = effects.Play(GlowOf(tier), chest + OverTheLid, Vector3.Zero, Scale, float.PositiveInfinity);
                crosshair.Rename(chestBase, name);
                _renamed = chestBase;
                break;
            case DelveMark.Gone:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(markName), mark, "A delve mark no client shows.");
        }
    }

    private static string GlowOf(DelveTier tier) => tier switch
    {
        DelveTier.Standard => StandardGlow,
        DelveTier.Epic => EpicGlow,
        DelveTier.Legendary => LegendaryGlow,
    };

    private void Clear()
    {
        effects.Stop(_shown);
        _shown = VisualEffectHandle.None;
        if (_renamed == 0)
            return;

        crosshair.Restore(_renamed);
        _renamed = 0;
    }
}
