using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Server;

// A light a piece brings with it, which every player's game stands where the piece stands: its colour and how far it
// reaches, in centimetres. For a piece that shines without a light of the game's own, a fire of the remaster's.
internal sealed class PieceLightSettings
{
    public byte Red { get; set; } = 255;

    public byte Green { get; set; } = 150;

    public byte Blue { get; set; } = 60;

    public float Reach { get; set; } = 600f;

    public PieceLight ToLight() => new(Red, Green, Blue, Reach);
}
