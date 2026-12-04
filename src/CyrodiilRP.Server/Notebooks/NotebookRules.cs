using System.Globalization;
using OblivionMP.SDK.Common.Books;

namespace CyrodiilRP.Server.Notebooks;

// What a notebook may hold and how it reads in the game: its title centred on top, an empty line, then its text. A line
// that starts with a tab is centred. When the server allows ornaments, "{M}" at a line's start (after the tab, if any)
// draws the game's painted capital M, and a line that is just "{picture:knight-painting}" shows that picture of the
// game's books; "{scratch:knight-painting}", a picture scratched out, keeps its room empty. They count as the letters
// they are typed with.
internal static class NotebookRules
{
    public const string KeyPrefix = "cyrodiilrp.notebook.";

    // "Brief Journal", a plain quarto: a book with no script and no skill lesson, so a copy does nothing when read.
    public const uint BookBase = 0x0008239F;

    public const char Centre = '\t';

    // What writing in a notebook takes from the pack, unsaid: a quill and an inkwell to write, a knife to scratch letters off
    public const uint Quill = 0x00023D63;
    public const uint Inkwell = 0x00023D61;
    public const uint Knife = 0x00019117;

    private const char LineEnd = '\n';
    private const char Space = ' ';

    // What a scratched letter leaves: an em space, as wide as an M, so the gap shows in a proportional font
    public const char ScratchMark = '\u2003';
    private const char Markup = '<';
    private const char OpenInitial = '{';
    private const char CloseInitial = '}';
    private const int InitialMarkupLength = 3;
    private const string OpenPicture = "{picture:";
    private const string OpenScratch = "{scratch:";
    private const char ClosePicture = '}';

    public static string Key(long id) => KeyPrefix + id.ToString(CultureInfo.InvariantCulture);

    // False for a key that names no notebook.
    public static bool TryReadId(string key, out long id)
    {
        id = 0;
        return key.StartsWith(KeyPrefix, StringComparison.Ordinal)
               && long.TryParse(key.AsSpan(KeyPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out id)
               && id > 0;
    }

    public static string CleanTitle(string title) => title.Trim();

    // The text as kept: one kind of line end, nothing after the last line.
    public static string CleanText(string text) => text.ReplaceLineEndings("\n").TrimEnd();

    // The pictures a player may put in a notebook, by name.
    public static IReadOnlyList<string> ListPictures(NotebookSettings settings) =>
        settings.Ornaments switch
        {
            NotebookOrnaments.Allowed => BookPicture.Names.Except(settings.HiddenPictures, StringComparer.Ordinal).ToArray(),
            NotebookOrnaments.Escaped => [],
        };

    public static NotebookVerdict CheckTitle(string title, NotebookSettings settings)
    {
        if (title.Length == 0)
            return NotebookVerdict.TitleEmpty;
        if (title.Length > settings.MaxTitleLength)
            return NotebookVerdict.TitleTooLong;
        if (title.Contains(Markup))
            return NotebookVerdict.Markup;
        return title.Any(char.IsControl) ? NotebookVerdict.ControlCharacter : NotebookVerdict.Accepted;
    }

    // What every kept text keeps to. A picture the server hides later only reads as typed, so it is checked on writing.
    public static NotebookVerdict CheckText(string text, NotebookSettings settings)
    {
        if (text.Length > settings.MaxLength)
            return NotebookVerdict.TextTooLong;

        var lines = text.Split(LineEnd);
        if (lines.Length > settings.MaxLines)
            return NotebookVerdict.TooManyLines;
        if (text.Contains(Markup))
            return NotebookVerdict.Markup;

        return lines.Any(line => Body(line).Any(char.IsControl)) ? NotebookVerdict.ControlCharacter : NotebookVerdict.Accepted;
    }

    // A new text's pictures, which must be ones the server lets players use.
    public static NotebookVerdict CheckPictures(string text, NotebookSettings settings)
    {
        if (settings.Ornaments == NotebookOrnaments.Escaped)
            return NotebookVerdict.Accepted;

        var allowed = ListPictures(settings);
        return text.Split(LineEnd).Any(line => (ReadPicture(Body(line)) ?? ReadScratch(Body(line))) is { } name && !allowed.Contains(name, StringComparer.Ordinal))
            ? NotebookVerdict.UnknownPicture
            : NotebookVerdict.Accepted;
    }

    // A written notebook is paper: a letter taken out leaves a blank, a letter written goes over one, a picture is only
    // scratched out whole and its room stays. Its first text is written freely. The new text is compared line by line
    // with the kept one, letter by letter within a line, a line's or the text's trimmed end reading as blank.
    public static NotebookChange CompareAsPaper(string kept, string next)
    {
        if (kept.Length == 0)
            return new NotebookChange(next.Count(letter => !char.IsWhiteSpace(letter)), 0, ChangesPicture: false);

        var keptLines = kept.Split(LineEnd);
        var nextLines = next.Split(LineEnd);
        var written = 0;
        var scratched = 0;
        for (var i = 0; i < Math.Max(keptLines.Length, nextLines.Length); i++)
        {
            var now = i < nextLines.Length ? nextLines[i] : "";
            if (i >= keptLines.Length)
            {
                written += now.Count(letter => !char.IsWhiteSpace(letter));
                continue;
            }

            var was = keptLines[i];
            if (IsPictureLine(was))
            {
                if (now == was)
                    continue;
                if (ReadPicture(Body(was)) is not null && now == Scratched(was))
                {
                    scratched += 1;
                    continue;
                }

                return new NotebookChange(written, scratched, ChangesPicture: true);
            }

            for (var j = 0; j < Math.Max(was.Length, now.Length); j++)
            {
                var wasLetter = j < was.Length ? was[j] : Space;
                var nowLetter = j < now.Length ? now[j] : Space;
                if (wasLetter == nowLetter)
                    continue;

                scratched += IsBlank(wasLetter) ? 0 : 1;
                written += IsBlank(nowLetter) ? 0 : 1;
            }
        }

        return new NotebookChange(written, scratched, ChangesPicture: false);
    }

    // The new text with every letter of the kept one it turned into a space marked as scratched, whatever blank it sent
    public static string MarkScratches(string kept, string next)
    {
        if (kept.Length == 0)
            return next;

        var keptLines = kept.Split(LineEnd);
        var nextLines = next.Split(LineEnd);
        for (var i = 0; i < Math.Min(keptLines.Length, nextLines.Length); i++)
        {
            var marked = nextLines[i].ToCharArray();
            for (var j = 0; j < Math.Min(keptLines[i].Length, marked.Length); j++)
            {
                if (marked[j] == Space && !IsBlank(keptLines[i][j]))
                    marked[j] = ScratchMark;
            }

            nextLines[i] = new string(marked);
        }

        return string.Join(LineEnd, nextLines);
    }

    // A picture line as it reads scratched out: its picture's room, kept empty
    public static string Scratched(string line) => line.Replace(OpenPicture, OpenScratch, StringComparison.Ordinal);

    private static bool IsBlank(char letter) => letter is Space or ScratchMark;

    private static bool IsPictureLine(string line) => ReadPicture(Body(line)) is not null || ReadScratch(Body(line)) is not null;

    // A title and text that passed their checks. blank: a picture of nothing at a width and height (IBookPictures.Blank).
    public static BookText BuildBook(string title, string text, NotebookSettings settings, Func<int, int, BookPicture> blank)
    {
        var pictures = ListPictures(settings);
        List<BookLine> lines = [BookLine.Centered(title)];
        if (text.Length > 0)
        {
            lines.Add(BookLine.Empty);
            lines.AddRange(text.Split(LineEnd).Select(line => BuildLine(line, settings.Ornaments, pictures, blank)));
        }

        return BookText.Of(lines);
    }

    private static BookLine BuildLine(string line, NotebookOrnaments ornaments, IReadOnlyList<string> pictures, Func<int, int, BookPicture> blank)
    {
        var alignment = line.StartsWith(Centre) ? BookAlignment.Center : BookAlignment.Left;
        var body = Body(line);
        return ornaments switch
        {
            NotebookOrnaments.Allowed when ReadPicture(body) is { } name && pictures.Contains(name, StringComparer.Ordinal) =>
                BookLine.Of(BookPicture.Named(name), alignment),
            NotebookOrnaments.Allowed when ReadScratch(body) is { } name && pictures.Contains(name, StringComparer.Ordinal) =>
                BookLine.Of(blank(BookPicture.Named(name).Width, BookPicture.Named(name).Height), alignment),
            NotebookOrnaments.Allowed when ReadInitial(body) is { } initial => BookLine.Of(initial, body[InitialMarkupLength..], alignment),
            NotebookOrnaments.Allowed or NotebookOrnaments.Escaped => BookLine.Of(body, alignment),
        };
    }

    private static string Body(string line) => line.StartsWith(Centre) ? line[1..] : line;

    // The capital "{m}" or "{M}" at the start of a line asks for, null when it starts with no such markup.
    private static char? ReadInitial(string body) =>
        body.Length >= InitialMarkupLength && body[0] == OpenInitial && char.IsAsciiLetter(body[1]) && body[2] == CloseInitial
            ? char.ToUpperInvariant(body[1])
            : null;

    // The picture a line that is only "{picture:name}" asks for, null for any other line.
    private static string? ReadPicture(string body) => ReadWhole(body, OpenPicture);

    // The scratched picture a line that is only "{scratch:name}" keeps the room of, null for any other line.
    private static string? ReadScratch(string body) => ReadWhole(body, OpenScratch);

    private static string? ReadWhole(string body, string open) =>
        body.StartsWith(open, StringComparison.Ordinal) && body.EndsWith(ClosePicture) && body.IndexOf(ClosePicture) == body.Length - 1
            ? body[open.Length..^1]
            : null;
}
