namespace CyrodiilRP.Server.Notebooks;

// The notebook the window has open, with its text to read and write.
internal sealed record NotebookPageView(long Id, string Title, string Text);
