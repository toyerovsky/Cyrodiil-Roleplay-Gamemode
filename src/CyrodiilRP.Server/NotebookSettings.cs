using System.Text.Json.Serialization;
using CyrodiilRP.Data.Notebooks;
using CyrodiilRP.Server.Notebooks;
using OblivionMP.SDK.Common.Books;

namespace CyrodiilRP.Server;

internal sealed class NotebookSettings
{
    // A letter takes at most three bytes of UTF-8 (one outside the BMP is a pair of UTF-16 letters taking four), and a
    // line BookText.BytesPerLine more, which the book's text must fit.
    private const int MostBytesPerLetter = 3;
    private const int MostLinesEver = 1000;

    // Gold a new notebook costs.
    public int Price { get; set; } = 10;

    public int MaxTitleLength { get; set; } = 40;

    public int MaxLength { get; set; } = 4000;

    public int MaxLines { get; set; } = 200;

    // Whether "{M}" at the start of a line draws the game's painted capital and "{picture:name}" a picture, or both stay
    // as typed.
    [JsonConverter(typeof(JsonStringEnumConverter<NotebookOrnaments>))]
    public NotebookOrnaments Ornaments { get; set; } = NotebookOrnaments.Allowed;

    // Pictures of the game's books (BookPicture.Names) players may not put in a notebook, kept for the server's documents.
    public List<string> HiddenPictures { get; set; } = [];

    // The most letters one writing may scratch off a written notebook, so none is wiped at once.
    public int MaxScratches { get; set; } = 40;

    // A server owner's mistake stops the mod at start rather than turning into a rule nobody meant.
    public void Check()
    {
        if (Price < 0)
            throw new InvalidOperationException("notebooks in config.json: price must be 0 or more.");

        if (MaxTitleLength < 1 || MaxTitleLength > NotebookBook.MostTitleLength)
            throw new InvalidOperationException($"notebooks in config.json: maxTitleLength must be from 1 to {NotebookBook.MostTitleLength}.");

        if (MaxLength < 1 || MaxLength > NotebookBook.MostTextLength || MaxLines < 1 || MaxLines > MostLinesEver)
            throw new InvalidOperationException(
                $"notebooks in config.json: maxLength must be from 1 to {NotebookBook.MostTextLength}, maxLines from 1 to {MostLinesEver}.");

        if (MaxScratches < 1)
            throw new InvalidOperationException("notebooks in config.json: maxScratches must be 1 or more.");

        if (!Enum.IsDefined(Ornaments))
            throw new InvalidOperationException("notebooks in config.json: ornaments must be Allowed or Escaped.");

        if (HiddenPictures.FirstOrDefault(name => !BookPicture.TryNamed(name, out _)) is { } unknown)
            throw new InvalidOperationException($"notebooks in config.json: hiddenPictures names '{unknown}', which is no picture of the game's books.");

        // The title's line and the empty one under it, then the text
        var mostBytes = (MaxTitleLength + MaxLength) * MostBytesPerLetter + (MaxLines + 2) * BookText.BytesPerLine;
        if (mostBytes > BookText.MostBytes)
            throw new InvalidOperationException(
                $"notebooks in config.json: a full notebook could take {mostBytes} bytes, more than a book holds ({BookText.MostBytes}). Lower maxLength or maxLines.");
    }
}
