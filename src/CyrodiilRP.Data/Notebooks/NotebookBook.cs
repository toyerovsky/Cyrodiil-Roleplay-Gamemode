using Microsoft.EntityFrameworkCore;

namespace CyrodiilRP.Data.Notebooks;

public static class NotebookBook
{
    // The longest title and text the columns take: the server's own limits are kept under them.
    public const int MostTitleLength = ColumnLengths.NotebookTitle;

    public const int MostTextLength = ColumnLengths.NotebookText;

    public static Task<List<Notebook>> LoadAllAsync(CyrodiilContext db, CancellationToken ct) =>
        db.Notebooks.AsNoTracking().OrderBy(n => n.Id).ToListAsync(ct);

    public static async Task<long> AddAsync(CyrodiilContext db, Notebook notebook, CancellationToken ct)
    {
        notebook.Title = ColumnLengths.Cut(notebook.Title, ColumnLengths.NotebookTitle);
        notebook.Text = ColumnLengths.Cut(notebook.Text, ColumnLengths.NotebookText);
        db.Notebooks.Add(notebook);
        await db.SaveChangesAsync(ct);
        return notebook.Id;
    }

    // False when the notebook is gone.
    public static async Task<bool> WriteAsync(CyrodiilContext db, long id, string text, long writtenBy, DateTimeOffset writtenAt, CancellationToken ct)
    {
        var cut = ColumnLengths.Cut(text, ColumnLengths.NotebookText);
        return await db.Notebooks.Where(n => n.Id == id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(n => n.Text, cut)
                .SetProperty(n => n.WrittenBy, writtenBy)
                .SetProperty(n => n.WrittenAt, writtenAt), ct) > 0;
    }
}
