using CyrodiilRP.Data;
using CyrodiilRP.Data.Notebooks;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CyrodiilRP.Tests.Database;

public sealed class NotebookBookTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Now = Seeds.Now;

    [Fact]
    public async Task A_notebook_comes_back_as_it_was_written_and_its_new_text_with_its_writer()
    {
        var id = await AddAsync("Varro's ledger", "", createdBy: 11);

        Assert.True(await pg.RunAsync(db => NotebookBook.WriteAsync(db, id, "Jakben: 200 gold", 12, Now.AddHours(1), CancellationToken.None)));

        var notebook = Assert.Single(await LoadAsync(), n => n.Id == id);
        Assert.Equal("Varro's ledger", notebook.Title);
        Assert.Equal("Jakben: 200 gold", notebook.Text);
        Assert.Equal(11, notebook.CreatedBy);
        Assert.Equal(Now, notebook.CreatedAt);
        Assert.Equal(12, notebook.WrittenBy);
        Assert.Equal(Now.AddHours(1), notebook.WrittenAt);
    }

    [Fact]
    public async Task Writing_a_notebook_that_is_gone_says_so()
        => Assert.False(await pg.RunAsync(db => NotebookBook.WriteAsync(db, long.MaxValue, "x", 1, Now, CancellationToken.None)));

    [Fact]
    public async Task The_notebooks_load_in_the_order_they_were_bought()
    {
        var first = await AddAsync("First", "", createdBy: 1);
        var second = await AddAsync("Second", "", createdBy: 1);

        var ids = (await LoadAsync()).Select(n => n.Id).ToList();
        Assert.True(ids.IndexOf(first) < ids.IndexOf(second));
    }

    [Fact]
    public async Task A_title_is_never_empty_in_the_database()
    {
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync("", "", createdBy: 1));

        Assert.Equal("ck_notebooks_title", Assert.IsType<PostgresException>(refused.InnerException).ConstraintName);
    }

    [Fact]
    public async Task A_text_past_its_column_is_cut_whole_letters_only()
    {
        var id = await AddAsync("Long", "", createdBy: 1);
        var text = new string('a', NotebookBook.MostTextLength - 1) + "\U0001F4DC";

        await pg.RunAsync(db => NotebookBook.WriteAsync(db, id, text, 1, Now, CancellationToken.None));

        var stored = Assert.Single(await LoadAsync(), n => n.Id == id).Text;
        Assert.Equal(new string('a', NotebookBook.MostTextLength - 1), stored);
    }

    private Task<long> AddAsync(string title, string text, long createdBy) => pg.RunAsync(db => NotebookBook.AddAsync(db,
        new Notebook { Title = title, Text = text, CreatedBy = createdBy, CreatedAt = Now, WrittenBy = createdBy, WrittenAt = Now },
        CancellationToken.None));

    private Task<List<Notebook>> LoadAsync() => pg.RunAsync(db => NotebookBook.LoadAllAsync(db, CancellationToken.None));
}
