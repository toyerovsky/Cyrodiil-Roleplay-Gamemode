namespace CyrodiilRP.Server.Admin;

// What the panel asks for apart from its state, and what comes back under the same name.
internal static class AdminParts
{
    // A player's card, by number.
    public const string Card = "card";

    // Every ban, mute and freeze in force.
    public const string Sanctions = "sanctions";

    // A page of the audit, by an AdminAuditFilter as JSON.
    public const string Audit = "audit";

    // The game's items whose name or editor id holds the text, of a type or of any (an AdminItemFilter as JSON).
    public const string Items = "items";

    // A page of the roll log, by an AdminRollFilter as JSON.
    public const string Rolls = "rolls";

    public const string Gambling = "gambling";

    // A player's lore card in full, every field, by number (an AdminLoreView).
    public const string Lore = "lore";

    // Every faction (a list of StaffFactionView).
    public const string Factions = "factions";

    // One faction in full, by its id (a StaffFactionLookupView, its card null once the faction is gone).
    public const string Faction = "faction";

    // Every notice up on a board, newest first (a list of AdminNoticeView).
    public const string Notices = "notices";

    // Every plot, by its id (a list of AdminPlotView), for a role that marks plots.
    public const string Plots = "plots";
}
