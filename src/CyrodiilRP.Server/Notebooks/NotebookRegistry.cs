using System.Diagnostics.CodeAnalysis;

namespace CyrodiilRP.Server.Notebooks;

// Every notebook there is, by its id. Runs on the update thread.
internal sealed class NotebookRegistry
{
    private readonly Dictionary<long, NotebookRecord> _byId = [];

    public bool IsLoaded { get; private set; }

    public int Count => _byId.Count;

    public void Load(IEnumerable<NotebookRecord> notebooks)
    {
        _byId.Clear();
        foreach (var notebook in notebooks)
            _byId.Add(notebook.Id, notebook);
        IsLoaded = true;
    }

    // A new notebook, or a known one with its new text.
    public void Put(NotebookRecord notebook) => _byId[notebook.Id] = notebook;

    public bool TryFind(long id, [NotNullWhen(true)] out NotebookRecord? notebook) => _byId.TryGetValue(id, out notebook);
}
