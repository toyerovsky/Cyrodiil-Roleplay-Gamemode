namespace CyrodiilRP.Server.Zones;

// Since when each spawner's creatures all lie dead, by the spawner's ref id. A spawner is due once that has lasted the
// set time; one that has a living creature again, or whose dead are out of sight, starts over.
internal sealed class ZoneRespawnTimers
{
    private readonly Dictionary<uint, long> _deadSince = [];

    public int Count => _deadSince.Count;

    public List<uint> FindDue(IReadOnlySet<uint> allDead, long nowMs, int seconds)
    {
        foreach (var gone in _deadSince.Keys.Where(spawner => !allDead.Contains(spawner)).ToList())
            _deadSince.Remove(gone);

        var due = new List<uint>();
        foreach (var spawner in allDead)
        {
            if (!_deadSince.TryGetValue(spawner, out var since))
                _deadSince.Add(spawner, nowMs);
            else if (nowMs - since >= seconds * 1000L)
                due.Add(spawner);
        }
        return due;
    }

    public void Forget(uint spawner) => _deadSince.Remove(spawner);
}
