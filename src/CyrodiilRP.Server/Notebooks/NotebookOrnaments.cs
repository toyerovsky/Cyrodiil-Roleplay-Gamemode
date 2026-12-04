namespace CyrodiilRP.Server.Notebooks;

// What a notebook's ornament markup becomes, as the server owner sets it.
internal enum NotebookOrnaments
{
    // "{M}" at the start of a line is the game's painted capital M.
    Allowed,
    // "{M}" is written into the book as it was typed.
    Escaped,
}
