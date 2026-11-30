using System.Text.Json;
using CyrodiilRP.Server.Network;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// The architect page's search of the asset catalog's props. A page of what it found goes to the page, and each prop's
// key and asset to the game, which places it as any piece of the drawer.
[Service]
internal sealed partial class PropSearches(RpcHandlers rpc, OnlinePlayers online, Architects architects, Plots plots, ILogger logger)
{
    private void Start() => rpc.ArchitectSearchAsked += OnSearch;

    private void OnSearch(PlayerId id, string json)
    {
        if (!online.TryGet(id, out var player) || !architects.IsOpen(player))
            return;

        if (Read(player, json) is not { } asked)
            return;

        if (plots.Catalog is not { } catalog)
        {
            Send(player, new ArchitectFoundView(asked.Ask, Ready: false, 0, 0, []), []);
            return;
        }

        var presets = asked.Tab == PieceCategory.Props
            ? []
            : plots.Settings.PresetSearches.Where(each => each.Tab == asked.Tab).Select(each => each.ToPreset()).ToList();
        if (asked.Tab != PieceCategory.Props && presets.Count == 0)
        {
            logger.LogWarning("[CyrodiilRP] {Player} searched the props of the {Tab} tab, which searches none.", player.Ref, asked.Tab);
            return;
        }

        var page = catalog.Index.Find(new PropQuery(asked.Text, asked.Kind, asked.Size, asked.First, presets));
        var views = page.Props.Select(prop => new ArchitectPropView(prop.Piece.Key, prop.Name, prop.EditorId, PropIndex.KindOf(prop.Type),
            [(int)prop.Size.X, (int)prop.Size.Y, (int)prop.Size.Z], prop.Placements, CatalogPropRegistry.Site + prop.Picture, prop.Description)).ToList();
        Send(player, new ArchitectFoundView(asked.Ask, Ready: true, page.Total, page.First, views), page.Props.Select(prop => prop.Piece).ToList());
    }

    private void Send(OnlinePlayer player, ArchitectFoundView view, List<Piece> pieces) =>
        rpc.SendArchitectFound(player.Id, JsonSerializer.Serialize(view, ArchitectJson.Default.ArchitectFoundView),
            pieces.Select(p => p.Key).ToArray(), pieces.Select(p => p.Asset).ToArray(), pieces.Select(p => p.Scale).ToArray());

    // Null for a page's garbage: no query, a kind or size outside the lists, words too long or a page before the first.
    private ArchitectPropQuery? Read(OnlinePlayer player, string json)
    {
        ArchitectPropQuery? asked;
        try
        {
            asked = JsonSerializer.Deserialize(json, ArchitectJson.Default.ArchitectPropQuery);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "[CyrodiilRP] {Player} sent a search of the props that is no search.", player.Ref);
            return null;
        }

        if (asked is null || asked.Text is null || asked.Text.Length > PropIndex.MostTextLength || asked.First < 0
            || !Enum.IsDefined(asked.Kind) || !Enum.IsDefined(asked.Size) || !Enum.IsDefined(asked.Tab))
        {
            logger.LogWarning("[CyrodiilRP] {Player} sent a search of the props outside its limits.", player.Ref);
            return null;
        }

        return asked;
    }
}
