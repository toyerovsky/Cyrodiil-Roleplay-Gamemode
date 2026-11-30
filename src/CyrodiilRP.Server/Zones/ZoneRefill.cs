namespace CyrodiilRP.Server.Zones;

// A spawner whose roll left no creature rolls again from this list, up to "tries" times. No tries turns it off.
internal sealed class ZoneRefill
{
    public const int MostTries = 10;

    public string List { get; set; } = string.Empty;
    public int Tries { get; set; }

    public uint ListForm() => ZoneMap.TryParseFormId(List, out var form) ? form : 0;

    public bool Allows(int triesDone) => triesDone < Tries;

    public bool IsValid() => Tries == 0 || (Tries is > 0 and <= MostTries && ListForm() != 0);
}
