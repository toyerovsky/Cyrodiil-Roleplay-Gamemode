namespace CyrodiilRP.Server.Zones;

// One of the people the game's leveled lists roll (a bandit, a conjurer), with the race and sex a player sees.
internal sealed record ZonePerson(string Form, string Race, bool Female)
{
    public uint FormId() => ZoneMap.TryParseFormId(Form, out var form) ? form : 0;

    public bool LooksLike(ZonePerson other) => Race == other.Race && Female == other.Female;
}
