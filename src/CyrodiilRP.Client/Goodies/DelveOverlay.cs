using System.Numerics;
using CyrodiilRP.Client.Pages;
using CyrodiilRP.Common.Goodies;
using Microsoft.Extensions.Logging;
using ReadyM.Cef;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// The progress of the player's dungeon run over the health bar, only to be read: the creatures slain out of all, then
// that the chest is open. It comes with the chest's mark and goes with it.
[Service]
internal sealed partial class DelveOverlay(WebPages pages, RpcHandlers rpc, PageLocale locale, ILogger logger)
{
    private const string PageName = "delve";

    private OverlayPage? _page;

    // The progress shown, none outside a run or once the share is taken.
    private DelveProgressShown? _shown;

    private OverlayPage Page => _page ??= new OverlayPage(pages, locale, PageName, WebPages.DelveLayer, SendLocale);

    private void Start()
    {
        rpc.DelveProgressed += OnProgress;
        rpc.DelveMarked += OnMarked;
        locale.Changed += Page.ApplyLocale;
    }

    private void Stop()
    {
        rpc.DelveProgressed -= OnProgress;
        rpc.DelveMarked -= OnMarked;
        locale.Changed -= Page.ApplyLocale;
    }

    private void OnProgress(string banner, int slain, int creatures, string tier)
    {
        if (!Enum.TryParse<DelveBanner>(banner, out var parsedBanner) || !Enum.IsDefined(parsedBanner)
            || !Enum.TryParse<DelveTier>(tier, out var parsedTier) || !Enum.IsDefined(parsedTier))
        {
            logger.LogWarning("[CyrodiilRP] The server sent a delve progress '{Banner}' of tier '{Tier}', which this client does not know.", banner, tier);
            return;
        }

        _shown = new DelveProgressShown(parsedBanner, slain, creatures, parsedTier);
        if (Page.Opened is null)
        {
            pages.ShowAlways(Page.Open());
            return;
        }

        if (Page.IsReady)
            Send(Page.Opened.Browser, _shown);
    }

    private void OnMarked(Vector3 chest, string mark, string tier, uint chestBase, string name)
    {
        if (mark != nameof(DelveMark.Gone) || _shown is null)
            return;

        _shown = null;
        if (Page.Opened is { } page && Page.IsReady)
            SendHidden(page.Browser);
    }

    [ReceiveFromCef]
    private void OnDelveReady(BrowserHandle browser)
    {
        Page.MarkReady(browser);
        if (_shown is { } shown)
            Send(browser, shown);
    }

    private void Send(BrowserHandle browser, DelveProgressShown shown) =>
        SendProgress(browser, shown.Banner.ToString(), shown.Slain, shown.Creatures, shown.Tier.ToString());

    [SendToCef]
    private partial void SendLocale(BrowserHandle browser, string locale);

    // banner: Waiting, Slain or Open. tier: Standard, Epic or Legendary.
    [SendToCef]
    private partial void SendProgress(BrowserHandle browser, string banner, int slain, int creatures, string tier);

    [SendToCef]
    private partial void SendHidden(BrowserHandle browser);

    private sealed record DelveProgressShown(DelveBanner Banner, int Slain, int Creatures, DelveTier Tier);
}
