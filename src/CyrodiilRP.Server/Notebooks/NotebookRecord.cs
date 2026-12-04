namespace CyrodiilRP.Server.Notebooks;

// A notebook as the server keeps it in memory: what its item is named and what it reads.
internal sealed record NotebookRecord(long Id, string Title, string Text)
{
    public string Key => NotebookRules.Key(Id);
}
