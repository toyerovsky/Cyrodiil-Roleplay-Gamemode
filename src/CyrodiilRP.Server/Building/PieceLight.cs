namespace CyrodiilRP.Server.Building;

// A light a piece brings with it: its colour and how far it reaches, in centimetres.
internal sealed record PieceLight(byte Red, byte Green, byte Blue, float Reach);
