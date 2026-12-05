using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Common.Chat;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Ground;

// Clears what players dropped on the ground once a round (ground.clearEveryMinutes), after warnings in everyone's chat.
[Service]
internal sealed partial class GroundClearing(IEntities entities, RpChat chat, RpConfig config, Timers timers, ILogger logger)
{
    private const string StepJob = "ground.clear";

    private IReadOnlyList<GroundClearingStep> _round = [];

    private void Start()
    {
        if (!config.Ground.Clears)
        {
            logger.LogInformation("[CyrodiilRP] Items on the ground are never cleared (ground.clearEveryMinutes is 0).");
            return;
        }

        _round = GroundClearingRules.RoundOf(config.Ground.ClearEvery, config.Ground.WarnSeconds);
        StartRound();
    }

    private void StartRound()
    {
        foreach (var step in _round)
            timers.RunAfter(StepJob, step.At, () => Run(step));
    }

    private void Run(GroundClearingStep step)
    {
        switch (step.Kind)
        {
            case GroundClearingStepKind.Warn:
                chat.Broadcast(ChatLineKind.System, GroundText.ClearingSoon(step.SecondsLeft));
                break;
            case GroundClearingStepKind.Clear:
                Clear();
                StartRound();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step), step.Kind, "Unknown ground clearing step");
        }
    }

    private void Clear()
    {
        var dropped = new List<DroppedItem>();
        foreach (var item in entities.Query<DroppedItem>())
        {
            if (GroundClearingRules.IsLeftByPlayer(item.RefId, item.SeededCount, item.IsPersistent))
                dropped.Add(item.Keep());
        }

        foreach (var item in dropped)
            entities.Delete(item);

        chat.Broadcast(ChatLineKind.System, GroundText.Cleared);
        logger.LogInformation("[CyrodiilRP] Cleared {Count} items players left on the ground.", dropped.Count);
    }
}
