using System.Numerics;
using CyrodiilRP.Client.Pages;
using OblivionMP.SDK;
using ReadyM.Cef;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// The card of what a goodie box or a delve chest gave, only to be read: the prizes are in the pack already, so it holds
// no mouse or keys and goes by itself (the page's own timer), or as the player moves. A card that held the input once
// kept the player under a cursor over a page the game never drew; read only, such a card costs nothing. Always shown, as
// the delve progress is, and opened as a run starts, so a chest's card does not wait on a page still loading. Game
// thread only.
[Service]
internal sealed partial class LootOverlay(WebPages pages, RpcHandlers rpc, PageLocale locale, IInput input)
{
    private const string PageName = "loot";

    // A move this soon after the card came does not take it away: one walking as it comes still sees it.
    private const float StillShownSeconds = 1.5f;

    // As long as the page shows a card (SHOWN_MS in ui/loot).
    private const float ShownSeconds = 10f;

    // When the card shown came, in Time.Elapsed seconds; null while none is.
    private float? _shownSince;

    private OverlayPage? _page;

    // A card that came while the page was still loading.
    private string? _pending;

    private OverlayPage Page => _page ??= new OverlayPage(pages, locale, PageName, WebPages.LootLayer, SendLocale);

    private void Start()
    {
        rpc.LootCardShown += OnCard;
        rpc.DelveProgressed += OnDelveProgressed;
        locale.Changed += Page.ApplyLocale;
    }

    private void Stop()
    {
        rpc.LootCardShown -= OnCard;
        rpc.DelveProgressed -= OnDelveProgressed;
        locale.Changed -= Page.ApplyLocale;
    }

    private void OnDelveProgressed(string banner, int slain, int creatures, string tier) => Ensure();

    private void OnCard(string state)
    {
        var page = Ensure();
        _shownSince = Time.Elapsed;
        if (Page.IsReady)
            SendState(page.Browser, state);
        else
            _pending = state;
    }

    private void Update()
    {
        if (_shownSince is not { } since)
            return;

        var shownFor = Time.Elapsed - since;
        if (shownFor >= ShownSeconds)
        {
            _shownSince = null;
            return;
        }

        if (shownFor < StillShownSeconds || input.MoveAxis == Vector2.Zero || Page.Opened is not { } page || !Page.IsReady)
            return;

        _shownSince = null;
        SendFaded(page.Browser);
    }

    private WebPage Ensure()
    {
        if (Page.Opened is { } opened)
            return opened;

        var page = Page.Open();
        pages.ShowAlways(page);
        return page;
    }

    [ReceiveFromCef]
    private void OnLootReady(BrowserHandle browser)
    {
        Page.MarkReady(browser);
        if (_pending is not { } state)
            return;

        _pending = null;
        SendState(browser, state);
    }

    [SendToCef]
    private partial void SendLocale(BrowserHandle browser, string locale);

    [SendToCef]
    private partial void SendState(BrowserHandle browser, string json);

    [SendToCef]
    private partial void SendFaded(BrowserHandle browser);
}
