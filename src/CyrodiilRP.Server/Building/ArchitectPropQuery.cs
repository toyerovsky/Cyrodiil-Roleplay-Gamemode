namespace CyrodiilRP.Server.Building;

// A search the architect page asks for. Ask: the page's number for it, sent back with the answer so a late answer to an
// older search is left out. Tab: the drawer's tab it searches from, Props for the whole catalog, another tab within its
// preset.
internal sealed record ArchitectPropQuery(int Ask, PieceCategory Tab, string Text, PropKind Kind, PropSize Size, int First);
