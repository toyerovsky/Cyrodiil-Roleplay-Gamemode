using CyrodiilRP.Common.Building;

namespace CyrodiilRP.Server.Building;

// What the architect page shows, the drawer's pieces apart (ArchitectPieceParts). Staff: the staff on duty, who mark
// plots, move signs and remove plots, which a player's page does not offer. Plot: null while choosing or marking.
// Plots: the ones within reach while choosing, the nearest first. Form: what a new plot starts with, and its limits.
// Presets: the drawer's tabs that list the catalog's props under their own pieces. Interiors: what a plot's home may be.
// Pays: the builder pays for pieces in materials (the staff on duty do not). Materials: every building material and how
// much of it the pack holds.
internal sealed record ArchitectView(
    ArchitectTool Tool,
    bool Staff,
    ArchitectPlotView? Plot,
    IReadOnlyList<ArchitectPlotChoice> Plots,
    IReadOnlyList<ArchitectKitView> Kits,
    IReadOnlyList<PieceCategory> Categories,
    IReadOnlyList<PieceCategory> Presets,
    ArchitectFormView Form,
    IReadOnlyList<ArchitectInteriorView> Interiors,
    bool Pays,
    IReadOnlyList<ArchitectMaterialView> Materials);
