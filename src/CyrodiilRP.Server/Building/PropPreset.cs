namespace CyrodiilRP.Server.Building;

// What a drawer's tab searches the catalog for, beside the words typed: the record types and the categories (each with
// everything under it), none for any, and words a prop found must have one of (empty for any).
internal sealed record PropPreset(IReadOnlyList<PropType> Types, IReadOnlyList<string> Categories, string Words)
{
    public bool Holds(CatalogProp prop) =>
        (Types.Count == 0 || Types.Contains(prop.Type))
        && (Categories.Count == 0 || Categories.Any(path => prop.Category == path || prop.Category.StartsWith(path + "/", StringComparison.Ordinal)));
}
