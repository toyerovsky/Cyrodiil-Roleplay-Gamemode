using System.Diagnostics.CodeAnalysis;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Building;

// The homes' dimensions made since the server started, by the home's plot id. Update thread only.
internal sealed class HomeDimensionRegistry
{
    private readonly Dictionary<long, HomeDimension> _homes = [];

    public IReadOnlyList<DimensionId> Live => _homes.Values.Select(home => home.Dimension).ToList();

    public bool TryFind(long homeId, [NotNullWhen(true)] out HomeDimension? home) => _homes.TryGetValue(homeId, out home);

    public bool TryFind(DimensionId dimension, [NotNullWhen(true)] out HomeDimension? home)
    {
        home = _homes.Values.FirstOrDefault(each => each.Dimension == dimension);
        return home is not null;
    }

    public void Put(HomeDimension home) => _homes[home.HomeId] = home;

    public bool Remove(long homeId) => _homes.Remove(homeId);
}
