namespace CyrodiilRP.Server.Notebooks;

// What a new text does to a notebook's kept one, as on paper: letters written in (into blank space, over a letter, or
// past the end), letters scratched off (to blank space, or under a letter written over them, a picture counting as one),
// and whether it changes a picture other than scratching it out, which paper does not allow.
internal readonly record struct NotebookChange(int Written, int Scratched, bool ChangesPicture);
