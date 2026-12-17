namespace CyrodiilRP.Server.Building;

// So many of one building material, by its key (BuildingSettings.Materials).
internal sealed record MaterialAmount(string Material, int Count);
