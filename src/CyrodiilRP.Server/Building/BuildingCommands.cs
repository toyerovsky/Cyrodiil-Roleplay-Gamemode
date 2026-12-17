using System.Globalization;
using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Players;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// /aplot marks a new plot in architect mode, takes the one the staff member stands on away and lists them. /abuild opens
// architect mode on the plot they stand on, or off a plot on the list of plots around to choose from or mark a new one.
// A player's /build opens it on a plot they may build on, and /plot lets the owner say who builds there with them.
[Service]
internal sealed partial class BuildingCommands(
    CommandRegistry commands,
    Proximity proximity,
    Plots plots,
    Architects architects,
    PlotAccess access,
    PlotSharing sharing,
    PlotAdministration administration,
    BuildingReferences references,
    PlotRemovals removals,
    Homes homes)
{
    private const string New = "new";
    private const string Remove = "remove";
    private const string List = "list";
    private const string Sweep = "sweep";

    // How far round the staff member /aplot sweep looks, in centimetres.
    private const float SweepReach = 5000f;
    private const float CentimetresPerMetre = 100f;
    private const string PlayerBuild = "build";
    private const string PlayerPlot = "plot";
    private const string Invite = "invite";
    private const string Builders = "builders";
    private const string Share = "share";
    private const string On = "on";
    private const string Off = "off";
    private const char IdMark = '#';

    private void Start()
    {
        commands.AddStaff(StaffPermissions.Plot, BuildingText.CmdPlot, RunPlot, needsCharacter: true);
        commands.AddStaff(StaffPermissions.Build, BuildingText.CmdBuild, RunBuild, needsCharacter: true);
        commands.Add(new CommandSpec { Name = PlayerBuild, Usage = BuildingText.CmdPlayerBuild, Category = CommandCategory.General, NeedsCharacter = true },
            RunPlayerBuild);
        commands.Add(new CommandSpec { Name = PlayerPlot, Usage = BuildingText.CmdPlayerPlot, Category = CommandCategory.General, NeedsCharacter = true },
            RunPlayerPlot);
    }

    // On the plot stood on when they may build there, otherwise the list of the plots around they may build on.
    private void RunPlayerBuild(CommandCall call)
    {
        if (call.Words.Count != 0)
        {
            call.Refuse(BuildingText.CmdPlayerBuild);
            return;
        }

        if (architects.IsOpen(call.Sender))
        {
            call.Refuse(BuildingText.AlreadyOpen);
            return;
        }

        if (!proximity.TryLocate(call.Sender.Id, out var area, out var position))
        {
            call.Refuse(BuildingText.NotInWorld);
            return;
        }

        if (homes.TryFindHomeHere(call.Sender, out var home) && access.MayBuild(call.Sender, home))
            architects.OpenBuilding(call.Sender, home);
        else if (plots.FindAt(area, position) is { } plot && access.MayBuild(call.Sender, plot))
            architects.OpenBuilding(call.Sender, plot);
        else if (plots.ListIn(area).Any(each => PlotReach.DistanceTo(each.Box, position) <= BuildingRules.WalkAway && access.MayBuild(call.Sender, each)))
            architects.OpenChoosing(call.Sender);
        else
            call.Refuse(BuildingText.NoPlotToBuild);
    }

    private void RunPlayerPlot(CommandCall call)
    {
        var verb = call.Words.Count > 0 ? call.Words[0].ToLowerInvariant() : string.Empty;
        if (verb is not (Invite or Remove or Builders or Share))
        {
            call.Refuse(BuildingText.CmdPlayerPlot);
            return;
        }

        if (FindOwned(call) is not { } plot)
            return;

        Action<Phrase, bool> answer = (text, done) =>
        {
            if (done)
                call.Reply(text);
            else
                call.Refuse(text);
        };
        switch (verb)
        {
            case Invite:
                if (call.TryTarget(1, out var target))
                    sharing.Invite(call.Sender, plot, target, answer);
                break;

            case Remove:
                if (FindBuilder(plot, call.SkipWords(1)) is { } builder)
                    sharing.Remove(call.Sender, plot, builder.CharacterId, answer);
                else
                    call.Refuse(BuildingText.BuilderUnknown);
                break;

            case Builders:
                var builders = plots.ListBuilders(plot.Id);
                call.Reply(builders.Count == 0 ? BuildingText.BuildersNone : BuildingText.BuildersList(string.Join(", ", builders.Select(b => b.Name))));
                call.Reply(plot.SharedWithFaction ? BuildingText.SharedOn : BuildingText.SharedOff);
                break;

            case Share:
                var word = call.Words.Count == 2 ? call.Words[1].ToLowerInvariant() : string.Empty;
                if (word is On or Off)
                    sharing.Share(call.Sender, plot, word == On, answer);
                else
                    call.Refuse(BuildingText.CmdPlayerPlot);
                break;

            default:
                throw new InvalidOperationException($"/plot {verb} passed the check of its verbs.");
        }
    }

    // The plot of the caller's own they stand on, or their only one. Refused to the caller otherwise.
    private PlotRecord? FindOwned(CommandCall call)
    {
        var own = call.Sender.Character is { } character ? plots.All.Where(plot => plot.OwnerCharacterId == character.Id).ToList() : [];
        if (own.Count == 0)
        {
            call.Refuse(BuildingText.NoOwnedPlot);
            return null;
        }

        if (proximity.TryLocate(call.Sender.Id, out var area, out var position) && plots.FindAt(area, position) is { } here
            && own.Exists(plot => plot.Id == here.Id))
            return here;

        if (own.Count == 1)
            return own[0];

        call.Refuse(BuildingText.WhichPlot);
        return null;
    }

    // By the builder's full name, whatever its letter case, or as #<character id>.
    private PlotBuilderRecord? FindBuilder(PlotRecord plot, string named)
    {
        var builders = plots.ListBuilders(plot.Id);
        if (named.Length > 1 && named[0] == IdMark && long.TryParse(named.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            return builders.FirstOrDefault(builder => builder.CharacterId == id);

        return builders.FirstOrDefault(builder => string.Equals(builder.Name, named.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    // new, remove (the plot stood on) and list here, the rest on a plot named by its id (PlotAdministration).
    private void RunPlot(CommandCall call)
    {
        var verb = call.Words.Count > 0 ? call.Words[0].ToLowerInvariant() : string.Empty;
        if (call.Words.Count > 1 && (verb == Remove || PlotAdministration.Verbs.Contains(verb)))
        {
            administration.Run(call, verb);
            return;
        }

        switch (call.Words.Count == 1 ? verb : string.Empty)
        {
            case New:
                Mark(call);
                break;

            case Remove:
                Take(call);
                break;

            case List:
                ListPlots(call);
                break;

            case Sweep:
                if (references.SweepNear(call.Sender, SweepReach) is { } swept)
                    call.Reply(BuildingText.Swept(swept, (int)(SweepReach / CentimetresPerMetre)));
                else
                    call.Refuse(BuildingText.NotInWorld);
                break;

            default:
                call.Refuse(BuildingText.CmdPlot);
                break;
        }
    }

    private void RunBuild(CommandCall call)
    {
        if (call.Words.Count != 0)
        {
            call.Refuse(BuildingText.CmdBuild);
            return;
        }

        if (architects.IsOpen(call.Sender))
        {
            call.Refuse(BuildingText.AlreadyOpen);
            return;
        }

        if (!proximity.TryLocate(call.Sender.Id, out var area, out var position))
        {
            call.Refuse(BuildingText.NotInWorld);
            return;
        }

        if (homes.TryFindHomeHere(call.Sender, out var home))
            architects.OpenBuilding(call.Sender, home);
        else if (plots.FindAt(area, position) is { } plot)
            architects.OpenBuilding(call.Sender, plot);
        else
            architects.OpenChoosing(call.Sender);
    }

    private void Mark(CommandCall call)
    {
        if (architects.IsOpen(call.Sender))
        {
            call.Refuse(BuildingText.AlreadyOpen);
            return;
        }

        if (!proximity.TryLocate(call.Sender.Id, out _, out _))
        {
            call.Refuse(BuildingText.NotInWorld);
            return;
        }

        if (homes.TryFindHomeHere(call.Sender, out _))
        {
            call.Refuse(BuildingText.HomeNoMarking);
            return;
        }

        architects.OpenMarking(call.Sender);
    }

    private void Take(CommandCall call)
    {
        if (FindStoodOn(call) is not { } plot)
            return;

        removals.Remove(call.Sender, plot, (text, done) =>
        {
            if (done)
                call.Reply(text);
            else
                call.Refuse(text);
        });
    }

    private void ListPlots(CommandCall call)
    {
        if (plots.All.Count == 0)
        {
            call.Reply(BuildingText.PlotsEmpty);
            return;
        }

        foreach (var plot in plots.All.OrderBy(p => p.Id))
            call.Reply(BuildingText.PlotEntry(plot.Id, plot.Area, plot.Kind, plot.Box.Width, plot.Box.Depth, plots.CountOn(plot.Id), plot.Price,
                plot.WeeklyTax));
    }

    // Refused to the caller when there is none.
    private PlotRecord? FindStoodOn(CommandCall call)
    {
        if (!proximity.TryLocate(call.Sender.Id, out var area, out var position))
        {
            call.Refuse(BuildingText.NotInWorld);
            return null;
        }

        if (plots.FindAt(area, position) is { } plot)
            return plot;

        call.Refuse(BuildingText.NoPlotHere);
        return null;
    }
}
