using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Common.Chat;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Ground;

// Clears what players dropped on the ground once a round (ground.clearEveryMinutes), after warnings in everyone's chat,
// and at once on the staff's /aclear.
[Service]
internal sealed partial class GroundClearing(
    IEntities entities,
    RpChat chat,
    RpConfig config,
    Timers timers,
    CommandRegistry commands,
    Audit audit,
    ILogger logger)
{
    private const string StepJob = "ground.clear";
    private const string ClearAction = "admin.clear";

    private IReadOnlyList<GroundClearingStep> _round = [];

    private void Start()
    {
        commands.AddStaff(StaffPermissions.Clear, AdminText.CmdClear, ClearNow);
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
                _ = Clear();
                StartRound();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step), step.Kind, "Unknown ground clearing step");
        }
    }

    private void ClearNow(CommandCall call)
    {
        if (call.Words.Count != 0)
        {
            call.Refuse(AdminText.ClearUsage);
            return;
        }

        var cleared = Clear();
        audit.Log(ClearAction, call.Sender.Ref, details: new ClearDetails(cleared));
        call.Reply(AdminText.ClearedNow(cleared));
    }

    private int Clear()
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
        return dropped.Count;
    }

    private sealed record ClearDetails(int Cleared);
}
