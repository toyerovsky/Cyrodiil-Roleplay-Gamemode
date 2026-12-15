using System.Diagnostics.CodeAnalysis;

namespace CyrodiilRP.Server.Building;

// The characters on their way into a home, inside one or on their way out, by character id. Update thread only.
internal sealed class HomeTripRegistry
{
    private readonly Dictionary<long, HomeTrip> _trips = [];

    public bool TryFind(long characterId, [NotNullWhen(true)] out HomeTrip? trip) => _trips.TryGetValue(characterId, out trip);

    public void Put(long characterId, HomeTrip trip) => _trips[characterId] = trip;

    public bool Remove(long characterId) => _trips.Remove(characterId);

    public IEnumerable<long> ListIn(long homeId) => _trips.Where(pair => pair.Value.HomeId == homeId).Select(pair => pair.Key).ToList();
}
