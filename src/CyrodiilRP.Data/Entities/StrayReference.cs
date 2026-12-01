namespace CyrodiilRP.Data;

// A game object of the building's (furniture, a container, a door) whose piece is gone while its cell was not loaded: the
// server takes it away once the cell is, and the row goes with it. RefId: the object's ref id.
public sealed class StrayReference
{
    public long RefId { get; set; }

    public DateTimeOffset Since { get; set; }
}
