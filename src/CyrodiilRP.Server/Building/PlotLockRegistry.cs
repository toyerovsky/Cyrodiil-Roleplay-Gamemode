using CyrodiilRP.Data;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// The containers and doors locked on plots, read once at the start. Kept apart from PlotLocks so the homes, which open
// every other door of a home, can leave these shut.
[Service]
internal sealed partial class PlotLockRegistry(Persistence persistence, Fire fire, Timers timers, ILogger logger)
{
    private const string LoadJob = "locks.load";

    private static readonly TimeSpan LoadRetry = TimeSpan.FromSeconds(10);

    private readonly HashSet<PlotLockKey> _locks = [];

    public IReadOnlyCollection<PlotLockKey> All => _locks;

    private void Start() => Load();

    public bool IsLocked(long plotId, uint refId) => _locks.Contains(new PlotLockKey(plotId, refId));

    public void Add(PlotLockKey key) => _locks.Add(key);

    public void Remove(PlotLockKey key) => _locks.Remove(key);

    private void Load() => fire.Run(LoadJob, LoadAsync);

    private async Task LoadAsync()
    {
        List<PlotLock> rows;
        try
        {
            rows = await persistence.Reader.RunAsync(PlotLockBook.LoadAsync);
        }
        catch (Exception exception) when (DatabaseFailures.Is(exception))
        {
            logger.LogWarning("[CyrodiilRP] The plot locks could not be read ({Problem}), trying again in {Seconds} s.",
                exception.GetBaseException().Message, LoadRetry.TotalSeconds);
            timers.RunAfter(LoadJob, LoadRetry, Load);
            return;
        }

        foreach (var row in rows)
            _locks.Add(new PlotLockKey(row.PlotId, (uint)row.RefId));
        logger.LogInformation("[CyrodiilRP] locks: {Count} containers and doors locked on plots.", rows.Count);
    }
}
