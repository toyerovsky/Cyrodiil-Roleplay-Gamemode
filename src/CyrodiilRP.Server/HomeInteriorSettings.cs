using System.Globalization;
using System.Numerics;
using CyrodiilRP.Server.Admin;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;

namespace CyrodiilRP.Server;

// An interior a plot's home may be: its key (kept with every home, so never renamed), the name and picture its chooser
// shows, the game's cells it covers by their form ids in hex (the first is the one entered), and where one arrives in it,
// in the game's own units and heading (radians), as the game's own door into it puts the player. Door: the ref id in hex of
// the interior's own door that the town's door leads to, which a home door leads to as a load door, empty for an interior
// no door of the game leads into. Seed: whether its copy gets the people and things the game keeps there; unseeded it keeps
// the house's walls and furniture alone. Starts: the pieces a new home of it starts with. HoldSeconds: how long whoever
// comes in is held still where they arrive, so a floor of the home's own is there before they fall, 0 for not at all.
internal sealed class HomeInteriorSettings
{
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Picture { get; set; } = string.Empty;

    public List<string> Cells { get; set; } = [];

    public float X { get; set; }

    public float Y { get; set; }

    public float Z { get; set; }

    public float Heading { get; set; }

    public string Door { get; set; } = string.Empty;

    public uint DoorRefId => Door.Length == 0 ? 0 : ReadCell(Door);

    public bool Seed { get; set; }

    public List<HomeStartSettings> Starts { get; set; } = [];

    // A house's shell: the buildings it is the inside of, and its doorways, to arrive by the one on the side of the house
    // the home's door stands. Empty for an interior of the game.
    public List<string> Buildings { get; set; } = [];

    public List<HouseShellDoorSettings> Ways { get; set; } = [];

    public int HoldSeconds { get; set; }

    // The game's heading turns clockwise from north, Unreal's yaw from east with Y the other way round.
    private const float HeadingToYaw = -90f;

    public IReadOnlyList<AreaId> ListAreas() => Cells.Select(cell => OblivionAreaIds.BuildInterior(ReadCell(cell))).ToList();

    public Vector3 Arrival => GameSpace.ToUnreal(X, Y, Z);

    public float ArrivalYaw => Heading * (180f / MathF.PI) + HeadingToYaw;

    // 0 when it is no hex number.
    public static uint ReadCell(string cell)
    {
        var digits = cell.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? cell[2..] : cell;
        return uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var form) ? form : 0;
    }
}
