namespace CyrodiilRP.Server.Notebooks;

// A window open on the notebooks: whose character reads it, and the notebook it shows, 0 for none.
internal sealed record OpenNotebookWindow(long CharacterId, long Shown);
