namespace CyrodiilRP.Data;

// A character inside a home: PlotId is the home's plot. Kept so one who left the game inside wakes up outside its door.
public sealed class HomeVisit
{
    public long CharacterId { get; set; }

    public long PlotId { get; set; }

    public DateTimeOffset EnteredAt { get; set; }
}
