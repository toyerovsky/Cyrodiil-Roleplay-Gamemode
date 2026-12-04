using ReadyM.Api.Idents;

namespace Roleplay.HungerAndThirst.Server;

// Each exempt player with who holds them, so one holder letting go leaves the others' hold in place.
internal sealed class ExemptionRegistry
{
    private readonly Dictionary<PlayerId, HashSet<string>> _holders = [];

    public IReadOnlyCollection<PlayerId> Players => _holders.Keys;

    public bool Contains(PlayerId player) => _holders.ContainsKey(player);

    // True when the player was not exempt before.
    public bool Add(PlayerId player, string by)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(by);
        if (_holders.TryGetValue(player, out var holders))
        {
            holders.Add(by);
            return false;
        }

        _holders[player] = new HashSet<string>(StringComparer.Ordinal) { by };
        return true;
    }

    // True when that was the last holder, so the player is no longer exempt.
    public bool Remove(PlayerId player, string by)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(by);
        if (!_holders.TryGetValue(player, out var holders) || !holders.Remove(by) || holders.Count > 0)
            return false;

        _holders.Remove(player);
        return true;
    }

    public void Forget(PlayerId player) => _holders.Remove(player);
}
