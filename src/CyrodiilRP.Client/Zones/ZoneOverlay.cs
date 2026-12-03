using CyrodiilRP.Client.Pages;
using ReadyM.Cef;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Zones;

// The zone's name over the game, only to be read: large and in its colour on entering, then small over the compass.
[Service]
internal sealed partial class ZoneOverlay(WebPages pages, RpcHandlers rpc, PageLocale locale, PawnWatch pawn)
{
    private const string PageName = "zone";
    private const float BannerSeconds = 10f;
    private const int MsPerSecond = 1000;

    private OverlayPage? _page;

    // The zone the character is in, none where no zone is.
    private ZoneShown? _shown;

    private OverlayPage Page => _page ??= new OverlayPage(pages, locale, PageName, WebPages.ZoneLayer, SendLocale);

    private void Start()
    {
        rpc.ZoneEntered += OnEntered;
        rpc.ZoneLeft += OnLeft;
        locale.Changed += Page.ApplyLocale;
    }

    private void Stop()
    {
        rpc.ZoneEntered -= OnEntered;
        rpc.ZoneLeft -= OnLeft;
        locale.Changed -= Page.ApplyLocale;
    }

    private void OnEntered(string text, string color)
    {
        _shown = new ZoneShown(text, color, null);
        if (Page.Opened is null)
            pages.ShowAlways(Page.Open());
    }

    private void OnLeft()
    {
        _shown = null;
        if (Page.Opened is { } page && Page.IsReady)
            SendLeft(page.Browser);
    }

    // The large name starts once the game shows the world: the server's word comes while a door still loads.
    private void Update()
    {
        if (_shown is not { Since: null } shown || Page.Opened is not { } page || !Page.IsReady
            || !pawn.HasSettled(WebPages.OverlaySettleSeconds))
            return;

        _shown = shown with { Since = Time.Elapsed };
        SendEntered(page.Browser, shown.Text, shown.Color, (int)(BannerSeconds * MsPerSecond));
    }

    // A page that loaded anew goes on from where the large name was.
    [ReceiveFromCef]
    private void OnZoneReady(BrowserHandle browser)
    {
        Page.MarkReady(browser);
        if (_shown is { Since: { } since } shown)
            SendEntered(browser, shown.Text, shown.Color, (int)(Math.Max(0, BannerSeconds - (Time.Elapsed - since)) * MsPerSecond));
    }

    [SendToCef]
    private partial void SendLocale(BrowserHandle browser, string locale);

    // bannerMs: how long the name stays large before it moves over the compass, 0 for there at once.
    [SendToCef]
    private partial void SendEntered(BrowserHandle browser, string text, string color, int bannerMs);

    [SendToCef]
    private partial void SendLeft(BrowserHandle browser);

    // Since: Time.Elapsed when the large name started, none while it waits for the world.
    private sealed record ZoneShown(string Text, string Color, float? Since);
}
