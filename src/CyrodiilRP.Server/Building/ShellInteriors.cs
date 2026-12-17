namespace CyrodiilRP.Server.Building;

// A house's shell as a home's interior: the shell interior's rooms (BuildingSettings.ShellInterior) with the shell standing
// far off them, so the home is the shell alone, a door out in each doorway (a copy of the door it was entered by) with a
// door marker where one arrives through it, and a hold while the shell stands.
internal static class ShellInteriors
{
    public const string Prefix = "shell-";

    // The game's heading turns clockwise from north, Unreal's yaw from east with Y the other way round.
    private const float HeadingToYaw = -90f;

    public static string KeyOf(HouseShellSettings shell) => Prefix + shell.Buildings[0].ToLowerInvariant();

    public static bool IsShell(string? key) => key is not null && key.StartsWith(Prefix, StringComparison.Ordinal);

    public static float YawOf(float heading) => heading * (180f / MathF.PI) + HeadingToYaw;

    public static HomeInteriorSettings Of(HouseShellSettings shell, HomeInteriorSettings rooms, BuildingSettings settings) => new()
    {
        Key = KeyOf(shell),
        Name = shell.Buildings[0],
        Picture = string.Empty,
        Cells = rooms.Cells,
        Door = string.Empty,
        X = rooms.X + settings.ShellAwayX,
        Y = rooms.Y,
        Z = rooms.Z,
        Heading = shell.Doors[0].Heading,
        HoldSeconds = settings.ShellHoldSeconds,
        Buildings = shell.Buildings,
        Ways = shell.Doors,
        Starts =
        [
            .. shell.Pieces,
            .. shell.Doors.SelectMany(door => new[]
            {
                door.Door,
                new HomeStartSettings { Piece = BuildingSettings.HomeMarkerKey, X = door.ArriveX, Y = door.ArriveY, Z = door.ArriveZ, Yaw = YawOf(door.Heading) },
            }),
        ],
    };
}
