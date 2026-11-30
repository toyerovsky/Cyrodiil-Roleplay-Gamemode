namespace CyrodiilRP.Server.Building;

// The asset catalog's props as the server ships them, and their words for the search.
internal sealed record PropCatalog(CatalogPropRegistry Props, PropIndex Index)
{
    // Megabytes to parse: never on the update thread.
    public static PropCatalog ReadShipped()
    {
        var props = CatalogPropRegistry.LoadShipped();
        return new PropCatalog(props, new PropIndex(props.All));
    }
}
