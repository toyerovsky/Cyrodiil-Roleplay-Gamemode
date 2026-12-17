using CyrodiilRP.Data.Dungeons;
using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Dungeons;

// The interiors seen to be dungeons, read once at the start: the door into one leads into a copy of it straight away.
[Service]
internal sealed partial class KnownDungeons(Persistence persistence, Fire fire, Timers timers, SystemClock clock, ILogger logger)
{
    private const string LoadJob = "dungeons.known_load";
    private const string LearnJob = "dungeons.known_learn";

    private static readonly TimeSpan LoadRetry = TimeSpan.FromSeconds(10);

    private readonly HashSet<AreaId> _known = [];

    private void Start() => Load();

    public bool Contains(AreaId area) => _known.Contains(area);

    // At once in memory, the row after it: a write that fails only costs the next first entry a reload.
    public void Learn(AreaId area)
    {
        if (!_known.Add(area))
            return;

        var id = area.ToManaged();
        var at = clock.UtcNow;
        logger.LogInformation("[CyrodiilRP] dungeons.known: {Area} is a dungeon, from now on entered in a copy.", id);
        fire.Run(LearnJob, () => persistence.Writer.EnqueueAsync(LearnJob, (db, ct) => KnownDungeonBook.LearnAsync(db, id, at, ct)));
    }

    private void Load() => fire.Run(LoadJob, LoadAsync);

    private async Task LoadAsync()
    {
        List<string> rows;
        try
        {
            rows = await persistence.Reader.RunAsync(KnownDungeonBook.ReadAllAsync);
        }
        catch (Exception exception) when (DatabaseFailures.Is(exception))
        {
            logger.LogWarning("[CyrodiilRP] The known dungeons could not be read ({Problem}), trying again in {Seconds} s.",
                exception.GetBaseException().Message, LoadRetry.TotalSeconds);
            timers.RunAfter(LoadJob, LoadRetry, Load);
            return;
        }

        foreach (var row in rows)
            _known.Add(new AreaId(row));
        logger.LogInformation("[CyrodiilRP] dungeons.known: {Count} dungeons entered in a copy.", rows.Count);
    }
}
