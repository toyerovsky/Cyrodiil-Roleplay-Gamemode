namespace CyrodiilRP.Data;

// A notebook, an item in the world: its title is the item's name and its text what the game shows when it is read.
// The characters are for the staff only, and no foreign key holds them: a notebook outlives the character who wrote it.
public sealed class Notebook
{
    public long Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public long CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public long WrittenBy { get; set; }

    public DateTimeOffset WrittenAt { get; set; }
}
