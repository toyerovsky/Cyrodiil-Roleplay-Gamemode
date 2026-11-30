namespace CyrodiilRP.Server.Building;

// A search of the asset catalog's props: words (empty for every prop), what they are, how big, the first of the page, and
// the drawer tab's presets it searches within, a prop found by any one of them (none for the whole catalog).
internal sealed record PropQuery(string Text, PropKind Kind, PropSize Size, int First, IReadOnlyList<PropPreset> Presets);
