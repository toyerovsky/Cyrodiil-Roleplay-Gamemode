using System.Numerics;
using OblivionMP.SDK.Common.Sounds;

namespace CyrodiilRP.Client.Fishing;

// The mode's own fishing sounds, which the pack puts in sounds/fishing beside the client's assembly.
internal static class FishingSounds
{
    private static readonly string Folder = Path.Combine(Path.GetDirectoryName(typeof(FishingSounds).Assembly.Location)!, "sounds", "fishing");

    public static readonly string Bite = Path.Combine(Folder, "bite.flac");
    public static readonly string Dive = Path.Combine(Folder, "dive.flac");
    public static readonly string FloatPlop = Path.Combine(Folder, "float-plop.flac");
    public static readonly string Landing = Path.Combine(Folder, "landing.flac");
    public static readonly string LineSnap = Path.Combine(Folder, "line-snap.flac");
    public static readonly string Nibble = Path.Combine(Folder, "nibble.flac");
    public static readonly string ReelDrag = Path.Combine(Folder, "reel-drag.flac");
    public static readonly string ReelRatchet = Path.Combine(Folder, "reel-ratchet.flac");
    public static readonly string Strike = Path.Combine(Folder, "strike.flac");
    public static readonly string Thrash = Path.Combine(Folder, "thrash.flac");

    // The files peak at -3 dBFS and the game's volume settings do not reach them.
    public const float SplashVolume = 0.6f;
    public const float TwitchVolume = 0.4f;
    public const float CueVolume = 0.6f;
    public const float ReelVolume = 0.35f;

    // Full across the longest cast, so the angler hears the float as loud as it was recorded, and gone at 60 m.
    private const float FullWithin = 2500f;
    private const float SilentBeyond = 6000f;

    public static SoundSettings At(Vector3 at, float volume) =>
        new() { Placement = new SoundPlacement(at, FullWithin, SilentBeyond), Volume = volume };
}
