namespace CyrodiilRP.Server.Building;

// Who placed a home's own pieces: its shell, and its door out and door marker. A home with nothing else in it is untouched,
// and a new interior takes them away.
internal static class HomeStartRefs
{
    public const string Shell = "building:home-shell";
    public const string Start = "building:home-start";

    public static bool IsStart(PlotObjectRecord piece) => piece.PlacedByRef is Shell or Start;
}
