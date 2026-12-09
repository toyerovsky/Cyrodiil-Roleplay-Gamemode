using CyrodiilRP.Client.Pages;
using ReadyM.Cef;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// The card of what a goodie box or a delve chest gave: the prizes are in the pack already, so the card only shows them
// and closing it tells the server nothing.
[Service]
internal sealed partial class LootOverlay(CefHost cef, WebPages pages, PageInput pageInput, RpcHandlers rpc, PageLocale locale)
{
    private const string PageName = "loot";

    private PageWindow? _window;

    private PageWindow Window => _window ??= new PageWindow(
        new OverlayPage(pages, locale, PageName, WebPages.LootLayer, SendLocale),
        cef, pageInput, SendState, SendClosed);

    private void Start()
    {
        rpc.LootCardShown += Window.Deliver;
        locale.Changed += Window.ApplyLocale;
    }

    private void Stop()
    {
        rpc.LootCardShown -= Window.Deliver;
        locale.Changed -= Window.ApplyLocale;
        Window.Close();
    }

    [ReceiveFromCef]
    private void OnLootReady(BrowserHandle browser) => Window.MarkReady(browser);

    // Esc or the close button on the page.
    [ReceiveFromCef]
    private void OnLootClose(BrowserHandle browser) => Window.Close();

    [SendToCef]
    private partial void SendLocale(BrowserHandle browser, string locale);

    [SendToCef]
    private partial void SendState(BrowserHandle browser, string json);

    [SendToCef]
    private partial void SendClosed(BrowserHandle browser);
}
