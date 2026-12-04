using System.Numerics;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common;
using OblivionMP.SDK.Common.Archetypes;
using ReadyM.Api.Idents;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Server.Entities;
using SdkSpawnPoints = OblivionMP.SDK.Serverside.World.SpawnPoints;

namespace CyrodiilRP.Server.Zones;

// Keeps each character's spawn point on the safe place it would come back to if it died now. Without one the client
// picks the place itself, and a place in another area left it loading for ever.
[Service]
internal sealed partial class ZoneHomes(RpConfig config, OnlinePlayers online, IEntities entities, SdkSpawnPoints spawnPoints, Timers timers, ILogger logger)
{
    private const string WatchJob = "zones.homes";
    private static readonly TimeSpan WatchEvery = TimeSpan.FromSeconds(1);

    private readonly Dictionary<PlayerId, Vector3> _lastOutside = [];
    private readonly Dictionary<PlayerId, ZoneSafeSpot> _home = [];
    private List<ZoneSafeSpot> _spots = [];
    private ZoneSafeSpot? _fixed;

    private void Start()
    {
        _spots = ZoneSafePlaces.In(config.Zones, new ZoneMap(config.Zones));
        foreach (var place in config.Zones.SafePlaces.Except(_spots.Select(spot => spot.Place)))
            logger.LogError("[CyrodiilRP] zones.homes: safe place '{Place}' lies in no zone and is left out.", place.Note);
        _fixed = _spots.FirstOrDefault(spot => spot.Place.Note == config.Zones.FixedSafePlace);
        logger.LogInformation("[CyrodiilRP] zones.homes knows {Count} safe places, fixed: {Fixed}.", _spots.Count, _fixed?.Place.Note ?? "none, the nearest by level");

        online.Left += Forget;
        timers.RunEvery(WatchJob, WatchEvery, Watch);
    }

    private void Forget(OnlinePlayer player)
    {
        _lastOutside.Remove(player.Id);
        _home.Remove(player.Id);
    }

    private void Watch()
    {
        if (!config.Zones.Enabled || _spots.Count == 0)
            return;

        foreach (var player in online.All.Where(player => player.IsLive && player.IsPlaying))
        {
            if (!entities.TryLookup(player.Id, out MainCharacter main) || !entities.TryGetScope(main, out Area area))
                continue;

            // The dead keep the home they had when they fell: where the body lies is where it died.
            if (main.HpBase > 0 && main.Hp <= 0)
                continue;

            // Inside a cave or a house the place is the last one outside: the way in.
            if (area.FullAreaId.Area == GameSpace.Outside)
                _lastOutside[player.Id] = main.Position;
            if (!_lastOutside.TryGetValue(player.Id, out var from))
                continue;

            var home = _fixed ?? ZoneSafePlaces.Nearest(_spots, from, main.Level);
            if (home is null || (_home.TryGetValue(player.Id, out var held) && held == home))
                continue;

            _home[player.Id] = home;
            spawnPoints.Set(main, new SpawnPoint(GameSpace.Outside, home.Place.At() + Teleports.Lift, home.Place.Yaw));
            logger.LogInformation("[CyrodiilRP] zones.homes: {Player} at level {Level} comes back at {Place}.", player.Id, main.Level, home.Place.Note);
        }
    }
}
