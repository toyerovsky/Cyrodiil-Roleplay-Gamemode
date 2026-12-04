namespace CyrodiilRP.Server.Notebooks;

// What a new notebook or its new text came to.
internal enum NotebookVerdict
{
    Accepted,
    TitleEmpty,
    TitleTooLong,
    TextTooLong,
    TooManyLines,
    // A '<', which the book page would read as the game's markup.
    Markup,
    // A tab anywhere but at the start of a line, or another letter that is no text.
    ControlCharacter,
    // "{picture:name}" naming no picture players may use here.
    UnknownPicture,
    // A picture in written text changed other than scratched out whole, which paper does not allow.
    PictureChanged,
    Poor,
    NotCarried,
    // The notebooks are not read from the database yet.
    NotReady,
}
