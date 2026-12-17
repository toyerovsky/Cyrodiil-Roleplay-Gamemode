using ReadyM.Api.Idents;
using CyrodiilRP.Common.Goodies;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Dungeons;

// The reward chest of each dungeon run, by the run's area, from the run's refill to its end.
[Service]
internal sealed partial class DelveChestRegistry
{
    private readonly Dictionary<FullAreaId, DelveChest> _chests = [];

    public IReadOnlyCollection<DelveChest> All => _chests.Values;

    public DelveChest? Find(FullAreaId area) => _chests.GetValueOrDefault(area);

    public DelveChest? FindByChest(uint refId) =>
        refId == 0 ? null : _chests.Values.FirstOrDefault(chest => chest.ChestRefId == refId);

    public void Begin(FullAreaId area, long nowMs, string? zone) =>
        _chests.Add(area, new DelveChest(area, DelveChestState.Waiting, zone, DelveTier.Standard, 0, default, false, 0, 0, nowMs,
            [], 0, default, default, DelveRestTry.Spot, 0f, PlayerId.Invalid, [], []));

    public void Put(DelveChest chest)
    {
        if (!_chests.ContainsKey(chest.Area))
            throw new InvalidOperationException($"No delve chest is kept for {chest.Area}.");
        _chests[chest.Area] = chest;
    }

    public void End(FullAreaId area) => _chests.Remove(area);
}
