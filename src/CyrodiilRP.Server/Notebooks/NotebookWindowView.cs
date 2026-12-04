namespace CyrodiilRP.Server.Notebooks;

// The notebooks' window, sent as it opens and after every change. Open: null while the reader picks one or buys one.
// Ornaments: whether "{M}" draws a painted capital, one of Initials, and "{picture:name}" one of Pictures, or both stay
// as typed.
internal sealed record NotebookWindowView(
    IReadOnlyList<NotebookItemView> Notebooks,
    NotebookPageView? Open,
    int Price,
    int Gold,
    int MaxTitleLength,
    int MaxLength,
    int MaxLines,
    NotebookOrnaments Ornaments,
    string Initials,
    IReadOnlyList<string> Pictures);
