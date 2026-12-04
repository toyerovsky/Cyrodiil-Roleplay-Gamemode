using System.Globalization;
using CyrodiilRP.Data;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Data.Characters;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using Microsoft.Extensions.Logging;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// What the staff do to a plot already marked, from /aplot or the admin panel's Plots tab, which runs the same lines: who
// owns it, whether it is for sale, its price, tax, height and kind, who builds on it, its sharing, and going there. A plot
// is named as #<id>, a character by the full name or as #<character id>, offline too.
[Service]
internal sealed partial class PlotAdministration(Plots plots, PlotSharing sharing, PlotRemovals removals, Persistence persistence, Teleports teleports,
    Audit audit, Fire fire, ILogger logger)
{
    public const string Owner = "owner";
    public const string Sale = "sale";
    public const string Terms = "terms";
    public const string Height = "height";
    public const string Kind = "kind";
    public const string Builder = "builder";
    public const string Share = "share";
    public const string Go = "go";
    public const string Remove = "remove";

    public static readonly IReadOnlyList<string> Verbs = [Owner, Sale, Terms, Height, Kind, Builder, Share, Go];

    private const string OwnerAction = "plot.owner";
    private const string TermsAction = "plot.terms";
    private const string Nobody = "none";
    private const string On = "on";
    private const string Off = "off";
    private const string Add = "add";
    private const char IdMark = '#';
    private const float CentimetresPerMetre = 100f;

    public void Run(CommandCall call, string verb)
    {
        if (FindPlot(call) is not { } plot)
            return;

        switch (verb)
        {
            case Owner:
                SetOwner(call, plot, call.SkipWords(2));
                break;
            case Sale:
                if (TrySwitch(call, 2, out var forSale))
                    SetTerms(call, plot, Read(plot) with { ForSale = forSale });
                break;
            case Terms:
                if (TryGold(call, 2, out var price) && TryGold(call, 3, out var tax))
                    SetTerms(call, plot, Read(plot) with { Price = price, WeeklyTax = tax });
                break;
            case Height:
                if (call.Words.Count == 3 && int.TryParse(call.Words[2], NumberStyles.None, CultureInfo.InvariantCulture, out var metres)
                    && metres is >= 1 and <= ArchitectRules.MostHeightMetres)
                    SetTerms(call, plot, Read(plot) with { Height = metres * CentimetresPerMetre });
                else
                    call.Refuse(BuildingText.StaffHeight(ArchitectRules.MostHeightMetres));
                break;
            case Kind:
                if (call.Words.Count == 3 && Enum.TryParse<PlotKind>(call.Words[2], ignoreCase: true, out var kind) && Enum.IsDefined(kind)
                    && call.Words[2].All(char.IsAsciiLetter))
                    SetTerms(call, plot, Read(plot) with { Kind = kind });
                else
                    call.Refuse(BuildingText.CmdPlot);
                break;
            case Builder:
                SetBuilder(call, plot);
                break;
            case Share:
                if (TrySwitch(call, 2, out var shared))
                    sharing.ShareByStaff(call.Sender, plot, shared, Answer(call));
                break;
            case Go:
                if (teleports.TryMove(call, call.Sender, plot.AreaId, plot.SignPosition, $"plot #{plot.Id}"))
                    call.Reply(BuildingText.StaffAtPlot(plot.Id));
                break;
            case Remove:
                removals.Remove(call.Sender, plot, Answer(call));
                break;
            default:
                throw new InvalidOperationException($"/aplot {verb} is no verb of PlotAdministration.");
        }
    }

    // The plot named second, as #<id>. Refused to the caller when there is none.
    private PlotRecord? FindPlot(CommandCall call)
    {
        if (call.Words.Count < 2 || !TryId(call.Words[1], out var id))
        {
            call.Refuse(BuildingText.CmdPlot);
            return null;
        }

        if (plots.TryFindPlot(id, out var plot))
            return plot;

        call.Refuse(BuildingText.PlotGone(id));
        return null;
    }

    private void SetOwner(CommandCall call, PlotRecord plot, string named)
    {
        if (string.Equals(named.Trim(), Nobody, StringComparison.OrdinalIgnoreCase))
        {
            WriteOwner(call, plot, null);
            return;
        }

        FindCharacter(call, named, character => WriteOwner(call, plot, character));
    }

    private void WriteOwner(CommandCall call, PlotRecord plot, CharacterName? owner)
    {
        fire.Run(OwnerAction, async () =>
        {
            PlotRecord? now;
            try
            {
                now = await plots.SetOwnerAsync(plot, owner?.Id);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] {Staff} could not give plot #{Plot} to character #{Character}.", call.Sender.Ref, plot.Id, owner?.Id);
                call.Refuse(BuildingText.ChangeFailed);
                return;
            }

            if (now is null)
            {
                call.Refuse(BuildingText.PlotGone(plot.Id));
                return;
            }

            audit.Log(OwnerAction, call.Sender.Ref, null, new OwnerDetails(plot.Id, plot.OwnerCharacterId, owner?.Id));
            call.Reply(owner is null ? BuildingText.StaffOwnerNone(plot.Id) : BuildingText.StaffOwnerSet(plot.Id, owner.Name));
        });
    }

    private void SetTerms(CommandCall call, PlotRecord plot, PlotTerms terms)
    {
        fire.Run(TermsAction, async () =>
        {
            PlotRecord? now;
            try
            {
                now = await plots.SetTermsAsync(plot, terms);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] {Staff} could not change the terms of plot #{Plot}.", call.Sender.Ref, plot.Id);
                call.Refuse(BuildingText.ChangeFailed);
                return;
            }

            if (now is null)
            {
                call.Refuse(BuildingText.PlotGone(plot.Id));
                return;
            }

            audit.Log(TermsAction, call.Sender.Ref, null, new TermsDetails(plot.Id, terms.Kind, terms.Price, terms.WeeklyTax,
                (int)MathF.Round(terms.Height / CentimetresPerMetre), terms.ForSale));
            call.Reply(BuildingText.StaffTerms(plot.Id, terms.Kind.ToString(), terms.Price, terms.WeeklyTax, (int)MathF.Round(terms.Height / CentimetresPerMetre)));
            call.Reply(terms.ForSale ? BuildingText.StaffForSale(plot.Id) : BuildingText.StaffNotForSale(plot.Id));
        });
    }

    // /aplot builder #<plot> add <name or #id>, or remove <name or #id> of its builders.
    private void SetBuilder(CommandCall call, PlotRecord plot)
    {
        var way = call.Words.Count > 3 ? call.Words[2].ToLowerInvariant() : string.Empty;
        var named = call.SkipWords(3);
        switch (way)
        {
            case Add:
                FindCharacter(call, named, character => sharing.InviteByStaff(call.Sender, plot, character, Answer(call)));
                break;
            case Remove:
                var builders = plots.ListBuilders(plot.Id);
                var builder = TryId(named, out var id)
                    ? builders.FirstOrDefault(each => each.CharacterId == id)
                    : builders.FirstOrDefault(each => string.Equals(each.Name, named.Trim(), StringComparison.OrdinalIgnoreCase));
                if (builder is null)
                    call.Refuse(BuildingText.BuilderUnknown);
                else
                    sharing.RemoveByStaff(call.Sender, plot, builder.CharacterId, Answer(call));
                break;
            default:
                call.Refuse(BuildingText.CmdPlot);
                break;
        }
    }

    // By #<character id> or the full name, from the database: the character may be offline.
    private void FindCharacter(CommandCall call, string named, Action<CharacterName> found)
    {
        var text = named.Trim();
        if (text.Length == 0)
        {
            call.Refuse(BuildingText.CmdPlot);
            return;
        }

        fire.Run("plots.find_character", async () =>
        {
            CharacterName? character;
            try
            {
                character = TryId(text, out var id)
                    ? await persistence.Reader.RunAsync((db, ct) => CharacterBook.FindByIdAsync(db, id, ct))
                    : await persistence.Reader.RunAsync((db, ct) => CharacterBook.FindByNameAsync(db, text, ct));
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] {Staff} could not look up the character '{Named}'.", call.Sender.Ref, text);
                call.Refuse(BuildingText.ChangeFailed);
                return;
            }

            if (character is null)
                call.Refuse(BuildingText.StaffNoCharacter(text));
            else
                found(character);
        });
    }

    private static PlotTerms Read(PlotRecord plot) => new(plot.Kind, plot.Price, plot.WeeklyTax, plot.Box.Height, plot.ForSale);

    private static bool TryId(string word, out long id)
    {
        id = 0;
        var digits = word.Trim().TrimStart(IdMark);
        return digits.Length > 0 && long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }

    private static bool TrySwitch(CommandCall call, int index, out bool on)
    {
        var word = call.Words.Count == index + 1 ? call.Words[index].ToLowerInvariant() : string.Empty;
        on = word == On;
        if (word is On or Off)
            return true;

        call.Refuse(BuildingText.CmdPlot);
        return false;
    }

    private static bool TryGold(CommandCall call, int index, out int gold)
    {
        gold = 0;
        if (call.Words.Count == 4 && int.TryParse(call.Words[index], NumberStyles.None, CultureInfo.InvariantCulture, out gold)
            && gold is >= 0 and <= ArchitectRules.MostGold)
            return true;

        call.Refuse(BuildingText.StaffGold(ArchitectRules.MostGold));
        return false;
    }

    private static Action<Phrase, bool> Answer(CommandCall call) => (text, done) =>
    {
        if (done)
            call.Reply(text);
        else
            call.Refuse(text);
    };

    private sealed record OwnerDetails(long Plot, long? Was, long? Now);

    private sealed record TermsDetails(long Plot, PlotKind Kind, int Price, int WeeklyTax, int HeightMetres, bool ForSale);
}
