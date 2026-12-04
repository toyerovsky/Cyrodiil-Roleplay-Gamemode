using System.Text.Json;
using CyrodiilRP.Server;
using CyrodiilRP.Tests.Fakes;
using CyrodiilRP.Server.Notebooks;
using OblivionMP.SDK.Common.Books;

namespace CyrodiilRP.Tests.Notebooks;

public sealed class NotebookRulesTests
{
    private static readonly NotebookSettings Settings = new();
    private static readonly NotebookSettings Escaped = new() { Ornaments = NotebookOrnaments.Escaped };

    // What IBookPictures.Blank stands in for where no line asks for one
    private static BookPicture Blank(int width, int height) => throw new InvalidOperationException($"No blank of {width} by {height} was expected.");

    [Fact]
    public void A_notebook_reads_its_title_centred_an_empty_line_then_its_text()
    {
        var book = NotebookRules.BuildBook("Varro's ledger", "Jakben: 200 gold\n\nRa'Jirr: 35 gold", Settings, Blank);

        Assert.Equal(["Varro's ledger", "", "Jakben: 200 gold", "", "Ra'Jirr: 35 gold"], book.Lines.Select(line => line.Text));
        Assert.Equal(
            [BookAlignment.Center, BookAlignment.Left, BookAlignment.Left, BookAlignment.Left, BookAlignment.Left],
            book.Lines.Select(line => line.Alignment));
    }

    [Fact]
    public void A_blank_notebook_reads_its_title_alone()
        => Assert.Equal(["Field notes"], NotebookRules.BuildBook("Field notes", "", Settings, Blank).Lines.Select(line => line.Text));

    [Fact]
    public void A_line_that_starts_with_a_tab_is_centred_without_it()
    {
        var line = NotebookRules.BuildBook("t", "\tTo be paid by the new moon", Settings, Blank).Lines[2];

        Assert.Equal(BookLine.Centered("To be paid by the new moon"), line);
    }

    [Fact]
    public void An_allowed_ornament_draws_the_painted_capital_and_keeps_the_rest_of_the_word()
    {
        var lines = NotebookRules.BuildBook("t", "{m}y debts\n\t{T}otal: 235 gold", Settings, Blank).Lines;

        Assert.Equal(BookLine.Of('M', "y debts", BookAlignment.Left), lines[2]);
        Assert.Equal(BookLine.Of('T', "otal: 235 gold", BookAlignment.Center), lines[3]);
    }

    [Fact]
    public void An_escaped_ornament_stays_as_it_was_typed()
    {
        var lines = NotebookRules.BuildBook("t", "{M}y debts\n\t{K}hajiit", Escaped, Blank).Lines;

        Assert.Equal(BookLine.Left("{M}y debts"), lines[2]);
        Assert.Equal(BookLine.Centered("{K}hajiit"), lines[3]);
        Assert.Equal(NotebookVerdict.Accepted,
            NotebookRules.CheckText("{K}hajiit", Escaped));
    }

    [Fact]
    public void A_key_names_a_notebook_by_its_id_and_nothing_else_reads_as_one()
    {
        Assert.Equal("cyrodiilrp.notebook.42", NotebookRules.Key(42));
        Assert.True(NotebookRules.TryReadId("cyrodiilrp.notebook.42", out var id));
        Assert.Equal(42, id);

        foreach (var other in new[] { "cyrodiilrp.notebook.", "cyrodiilrp.notebook.0", "cyrodiilrp.notebook.-3", "cyrodiilrp.notebook.4a",
                     "cyrodiilrp.notebook. 4", "cyrodiilrp.permit.freelance", "jobs.firewood" })
            Assert.False(NotebookRules.TryReadId(other, out _), other);
    }

    [Theory]
    [InlineData("", nameof(NotebookVerdict.TitleEmpty))]
    [InlineData("Ledger <of debts>", nameof(NotebookVerdict.Markup))]
    [InlineData("Tab\there", nameof(NotebookVerdict.ControlCharacter))]
    [InlineData("Two\nlines", nameof(NotebookVerdict.ControlCharacter))]
    [InlineData("Varro's ledger", nameof(NotebookVerdict.Accepted))]
    [InlineData("Księga długów", nameof(NotebookVerdict.Accepted))]
    public void A_title_is_checked_as_the_page_checks_it(string title, string expected)
        => Assert.Equal(Enum.Parse<NotebookVerdict>(expected), NotebookRules.CheckTitle(title, Settings));

    [Fact]
    public void A_title_holds_at_most_its_letters()
    {
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckTitle(new string('a', Settings.MaxTitleLength), Settings));
        Assert.Equal(NotebookVerdict.TitleTooLong, NotebookRules.CheckTitle(new string('a', Settings.MaxTitleLength + 1), Settings));
    }

    [Fact]
    public void A_text_holds_at_most_its_letters_and_lines()
    {
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckText(new string('a', Settings.MaxLength), Settings));
        Assert.Equal(NotebookVerdict.TextTooLong, NotebookRules.CheckText(new string('a', Settings.MaxLength + 1), Settings));
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckText(string.Join('\n', Enumerable.Repeat("x", Settings.MaxLines)), Settings));
        Assert.Equal(NotebookVerdict.TooManyLines, NotebookRules.CheckText(string.Join('\n', Enumerable.Repeat("x", Settings.MaxLines + 1)), Settings));
    }

    [Theory]
    [InlineData("Paid <IMG ID=\"BOOK/SEAL.DDS\">", nameof(NotebookVerdict.Markup))]
    [InlineData("a\tb", nameof(NotebookVerdict.ControlCharacter))]
    [InlineData("a\u0085b", nameof(NotebookVerdict.ControlCharacter))]
    [InlineData("one\ntwo", nameof(NotebookVerdict.Accepted))]
    [InlineData("", nameof(NotebookVerdict.Accepted))]
    [InlineData("\t\tb", nameof(NotebookVerdict.ControlCharacter))]
    [InlineData("\tCentred", nameof(NotebookVerdict.Accepted))]
    [InlineData("{M}y debts\n\t{T}otal", nameof(NotebookVerdict.Accepted))]
    [InlineData("{K}hajiit", nameof(NotebookVerdict.Accepted))]
    [InlineData("{q}uill", nameof(NotebookVerdict.Accepted))]
    [InlineData("a {K} inside a line is plain text", nameof(NotebookVerdict.Accepted))]
    public void A_text_takes_no_markup_and_no_control_letter_but_line_ends_and_a_leading_tab(string text, string expected)
        => Assert.Equal(Enum.Parse<NotebookVerdict>(expected), NotebookRules.CheckText(text, Settings));

    [Fact]
    public void A_text_is_kept_with_one_kind_of_line_end_and_nothing_after_its_last_line()
        => Assert.Equal("a\nb\nc", NotebookRules.CleanText("a\r\nb\rc\n\n  "));

    [Fact]
    public void The_fullest_notebook_the_settings_allow_still_fits_a_book()
    {
        var title = new string('क', Settings.MaxTitleLength);
        var lines = Enumerable.Repeat(new string('क', Settings.MaxLength / Settings.MaxLines), Settings.MaxLines);

        Assert.Equal(Settings.MaxLines + 2, NotebookRules.BuildBook(title, string.Join('\n', lines), Settings, Blank).Lines.Count);
    }

    [Theory]
    [InlineData(-1, 40, 4000, 200)]
    [InlineData(10, 0, 4000, 200)]
    [InlineData(10, 65, 4000, 200)]
    [InlineData(10, 40, 0, 200)]
    [InlineData(10, 40, 8001, 200)]
    [InlineData(10, 40, 4000, 0)]
    [InlineData(10, 40, 5220, 200)]
    public void Settings_that_could_break_a_notebook_stop_the_mod_at_start(int price, int maxTitleLength, int maxLength, int maxLines)
    {
        var settings = new NotebookSettings { Price = price, MaxTitleLength = maxTitleLength, MaxLength = maxLength, MaxLines = maxLines };

        Assert.Throws<InvalidOperationException>(settings.Check);
    }

    [Fact]
    public void The_largest_text_a_book_holds_passes_and_one_letter_more_does_not()
    {
        new NotebookSettings { MaxLength = 5219 }.Check();
        Assert.Throws<InvalidOperationException>(new NotebookSettings { MaxLength = 5220 }.Check);
    }

    [Fact]
    public void Ornaments_that_are_neither_allowed_nor_escaped_stop_the_mod_at_start()
        => Assert.Throws<InvalidOperationException>(new NotebookSettings { Ornaments = (NotebookOrnaments)7 }.Check);

    [Fact]
    public void Every_letter_has_a_painted_capital_now_K_Q_and_X_too()
    {
        var lines = NotebookRules.BuildBook("t", "{K}hajiit\n{q}uill\n{X}ivilai", Settings, Blank).Lines;

        Assert.Equal(['K', 'Q', 'X'], lines.Skip(2).Select(line => line.Initial));
    }

    [Fact]
    public void A_picture_line_shows_the_game_picture_and_a_tab_centres_it()
    {
        var lines = NotebookRules.BuildBook("Wanted", "\t{picture:knight-painting}\n{picture:emblem-restoration}\nGray Fox", Settings, Blank).Lines;

        Assert.Equal(BookLine.Of(BookPicture.Named("knight-painting"), BookAlignment.Center), lines[2]);
        Assert.Equal(BookLine.Of(BookPicture.Named("emblem-restoration"), BookAlignment.Left), lines[3]);
        Assert.Equal(BookLine.Left("Gray Fox"), lines[4]);
    }

    [Theory]
    [InlineData("see {picture:knight-painting}")]
    [InlineData("{picture:knight-painting} here")]
    [InlineData("{picture:knight-painting}}")]
    [InlineData("{Picture:knight-painting}")]
    public void Picture_markup_inside_a_line_is_plain_text(string line)
    {
        Assert.Equal(BookLine.Left(line), NotebookRules.BuildBook("t", line, Settings, Blank).Lines[2]);
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckPictures(line, Settings));
    }

    [Fact]
    public void A_picture_the_server_hides_or_that_does_not_exist_is_refused_on_writing_and_reads_as_typed()
    {
        var settings = new NotebookSettings { HiddenPictures = ["emblem-restoration"] };

        Assert.Equal(NotebookVerdict.UnknownPicture, NotebookRules.CheckPictures("{picture:emblem-restoration}", settings));
        Assert.Equal(NotebookVerdict.UnknownPicture, NotebookRules.CheckPictures("x\n\t{picture:seal-of-the-emperor}", settings));
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckPictures("{picture:knight-painting}", settings));
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckText("{picture:emblem-restoration}", settings));
        Assert.Equal(BookLine.Left("{picture:emblem-restoration}"), NotebookRules.BuildBook("t", "{picture:emblem-restoration}", settings, Blank).Lines[2]);
        Assert.DoesNotContain("emblem-restoration", NotebookRules.ListPictures(settings));
        Assert.Equal(BookPicture.Names.Count - 1, NotebookRules.ListPictures(settings).Count);
    }

    [Fact]
    public void Escaped_ornaments_leave_pictures_as_typed_and_offer_none()
    {
        Assert.Equal(BookLine.Left("{picture:knight-painting}"), NotebookRules.BuildBook("t", "{picture:knight-painting}", Escaped, Blank).Lines[2]);
        Assert.Equal(NotebookVerdict.Accepted, NotebookRules.CheckPictures("{picture:seal-of-the-emperor}", Escaped));
        Assert.Empty(NotebookRules.ListPictures(Escaped));
    }

    [Fact]
    public void A_picture_takes_no_more_of_a_book_than_its_markup_is_allowed()
    {
        foreach (var name in BookPicture.Names)
        {
            var markup = "{picture:" + name + "}";
            Assert.True(BookPicture.Named(name).Row.Length <= markup.Length * 3, name);
        }
    }

    [Fact]
    public void A_hidden_picture_the_game_has_none_of_stops_the_mod_at_start()
        => Assert.Throws<InvalidOperationException>(new NotebookSettings { HiddenPictures = ["imperial-seal"] }.Check);

    [Fact]
    public void The_page_bakes_a_picture_for_every_picture_of_the_game_books()
    {
        var baked = JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(Path.Combine(Repository.Root, "ui", "notebook", "pictures.json")))!;

        Assert.Equal(BookPicture.Names, baked.Keys.Order(StringComparer.Ordinal));
        Assert.All(BookPicture.Names, name => Assert.True(File.Exists(Path.Combine(Repository.Root, "ui", "notebook", "art", "pictures", name + ".webp")), name));
        Assert.All(BookPicture.Names, name => Assert.Equal([BookPicture.Named(name).Width, BookPicture.Named(name).Height], baked[name]));
    }

    [Fact]
    public void A_scratched_picture_keeps_its_room_as_a_blank_of_its_drawn_size()
    {
        var asked = new List<string>();
        var stand = BookPicture.Named("emblem-alteration");

        var lines = NotebookRules.BuildBook("t", "a\n\t{scratch:knight-painting}\nb", Settings, (width, height) =>
        {
            asked.Add($"{width}x{height}");
            return stand;
        }).Lines;

        Assert.Equal(["512x366"], asked);
        Assert.Equal(BookLine.Of(stand, BookAlignment.Center), lines[3]);
        Assert.Equal(BookLine.Left("{scratch:knight-painting}"), NotebookRules.BuildBook("t", "{scratch:knight-painting}", Escaped, Blank).Lines[2]);
        Assert.Equal(NotebookVerdict.UnknownPicture, NotebookRules.CheckPictures("{scratch:seal-of-the-emperor}", Settings));
    }

    [Fact]
    public void The_shipped_settings_pass()
        => new NotebookSettings().Check();
}
