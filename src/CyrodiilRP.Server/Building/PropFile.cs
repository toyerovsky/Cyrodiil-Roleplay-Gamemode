namespace CyrodiilRP.Server.Building;

// props.json: the asset catalog's props of one game build.
internal sealed record PropFile(string Game, string GeneratedAt, List<PropEntry> Props);
