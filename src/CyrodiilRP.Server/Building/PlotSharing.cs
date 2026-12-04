using CyrodiilRP.Data.Characters;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Faction;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// Who builds on a plot with its owner: the characters let build there, and the owner's faction by its ranks that hold
// Build. The owner changes it from /plot or architect mode's panel, within the most builders a plot has; the staff from
// /aplot or the admin panel, past it, and on a plot nobody owns (one for an event). Answer: the line for whoever changed
// it, and whether it was done.
[Service]
internal sealed partial class PlotSharing(
    Plots plots,
    PlotAccess access,
    Factions factions,
    OnlinePlayers online,
    RpChat chat,
    Audit audit,
    Callbacks callbacks,
    Fire fire,
    ILogger logger)
{
    private const string InviteAction = "plot.builder_add";
    private const string RemoveAction = "plot.builder_remove";
    private const string ShareAction = "plot.share";
    private const string ChangedEvent = "plot_sharing.changed";

    // Raised once a plot's builders or its sharing changed, so whoever shows them shows them again.
    public event Action<PlotRecord>? Changed;

    public void Invite(OnlinePlayer owner, PlotRecord plot, OnlinePlayer target, Action<Phrase, bool> answer)
    {
        if (!access.IsOwner(owner, plot))
        {
            answer(BuildingText.NotOwner, false);
            return;
        }

        if (target.Character is not { } character)
        {
            answer(BuildingText.BuilderNoCharacter, false);
            return;
        }

        if (plots.ListBuilders(plot.Id).Count >= plots.Settings.MostBuildersOnPlot)
        {
            answer(BuildingText.BuildersFull(plots.Settings.MostBuildersOnPlot), false);
            return;
        }

        Add(owner, plot, new CharacterName(character.Id, character.FullName), byStaff: false, answer);
    }

    // By the builder's character id, as the panel and /plot remove name them.
    public void Remove(OnlinePlayer owner, PlotRecord plot, long characterId, Action<Phrase, bool> answer)
    {
        if (access.IsOwner(owner, plot))
            Take(owner, plot, characterId, byStaff: false, answer);
        else
            answer(BuildingText.NotOwner, false);
    }

    public void Share(OnlinePlayer owner, PlotRecord plot, bool shared, Action<Phrase, bool> answer)
    {
        if (!access.IsOwner(owner, plot))
        {
            answer(BuildingText.NotOwner, false);
            return;
        }

        if (shared && factions.FindOf(owner) is null)
        {
            answer(BuildingText.ShareNoFaction, false);
            return;
        }

        SetShared(owner, plot, shared, byStaff: false, answer);
    }

    public void InviteByStaff(OnlinePlayer staff, PlotRecord plot, CharacterName character, Action<Phrase, bool> answer) =>
        Add(staff, plot, character, byStaff: true, answer);

    public void RemoveByStaff(OnlinePlayer staff, PlotRecord plot, long characterId, Action<Phrase, bool> answer) =>
        Take(staff, plot, characterId, byStaff: true, answer);

    // Sharing is with the owner's faction: a plot nobody owns has none to share with.
    public void ShareByStaff(OnlinePlayer staff, PlotRecord plot, bool shared, Action<Phrase, bool> answer)
    {
        if (shared && plot.OwnerCharacterId is null)
            answer(BuildingText.ShareNoOwner(plot.Id), false);
        else
            SetShared(staff, plot, shared, byStaff: true, answer);
    }

    private void Add(OnlinePlayer actor, PlotRecord plot, CharacterName character, bool byStaff, Action<Phrase, bool> answer)
    {
        if (character.Id == plot.OwnerCharacterId)
        {
            answer(BuildingText.BuilderSelf, false);
            return;
        }

        if (plots.IsBuilder(plot.Id, character.Id))
        {
            answer(BuildingText.BuilderAlready(character.Name), false);
            return;
        }

        fire.Run(InviteAction, async () =>
        {
            bool added;
            try
            {
                added = await plots.AddBuilderAsync(plot, character.Id, character.Name);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] {Actor} could not let character #{Character} build on plot #{Plot}.", actor.Ref, character.Id, plot.Id);
                answer(BuildingText.ChangeFailed, false);
                return;
            }

            if (!added)
            {
                answer(BuildingText.BuilderAlready(character.Name), false);
                return;
            }

            var target = online.All.FirstOrDefault(player => player.Character?.Id == character.Id);
            audit.Log(InviteAction, actor.Ref, target?.Ref, new BuilderDetails(plot.Id, character.Id));
            answer(byStaff ? BuildingText.StaffBuilderAdded(character.Name, plot.Id) : BuildingText.BuilderAdded(character.Name), true);
            if (target is { IsLive: true } && target != actor)
                chat.Notify(target, BuildingText.BuilderAddedYou(actor.Name));
            callbacks.Raise(ChangedEvent, Changed, plot);
        });
    }

    private void Take(OnlinePlayer actor, PlotRecord plot, long characterId, bool byStaff, Action<Phrase, bool> answer)
    {
        if (plots.ListBuilders(plot.Id).FirstOrDefault(builder => builder.CharacterId == characterId) is not { } builder)
        {
            answer(BuildingText.BuilderUnknown, false);
            return;
        }

        fire.Run(RemoveAction, async () =>
        {
            try
            {
                await plots.RemoveBuilderAsync(plot, characterId);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] {Actor} could not stop character #{Character} building on plot #{Plot}.", actor.Ref, characterId, plot.Id);
                answer(BuildingText.ChangeFailed, false);
                return;
            }

            audit.Log(RemoveAction, actor.Ref, null, new BuilderDetails(plot.Id, characterId));
            answer(byStaff ? BuildingText.StaffBuilderRemoved(builder.Name, plot.Id) : BuildingText.BuilderRemoved(builder.Name), true);
            callbacks.Raise(ChangedEvent, Changed, plot);
        });
    }

    private void SetShared(OnlinePlayer actor, PlotRecord plot, bool shared, bool byStaff, Action<Phrase, bool> answer)
    {
        fire.Run(ShareAction, async () =>
        {
            PlotRecord? now;
            try
            {
                now = await plots.ShareWithFactionAsync(plot, shared);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] {Actor} could not share plot #{Plot} with its owner's faction.", actor.Ref, plot.Id);
                answer(BuildingText.ChangeFailed, false);
                return;
            }

            if (now is null)
            {
                answer(BuildingText.PlotGone(plot.Id), false);
                return;
            }

            audit.Log(ShareAction, actor.Ref, null, new ShareDetails(plot.Id, shared));
            answer(byStaff ? shared ? BuildingText.StaffSharedOn(plot.Id) : BuildingText.StaffSharedOff(plot.Id) : shared ? BuildingText.SharedOn : BuildingText.SharedOff,
                true);
            callbacks.Raise(ChangedEvent, Changed, now);
        });
    }

    private sealed record BuilderDetails(long Plot, long Character);

    private sealed record ShareDetails(long Plot, bool Shared);
}
