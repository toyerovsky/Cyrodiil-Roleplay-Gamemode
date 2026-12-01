using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using ReadyM.Cef;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace Roleplay.HungerAndThirst.Client;

/// <summary>
/// The web page (web\hud.html, plain HTML) that draws the bars, in a viewport only as big as the bars.
/// <para>Only as big as the bars because of the mouse. CEF's input mode is Exclusive unless some mod changes it, and
/// that is global: while the game shows a cursor (any vanilla menu), a visible overlay takes every click on its whole
/// rectangle. So the viewport is small, never focusable, and collapsed while a menu is up.</para>
/// <para>A vanilla menu is open while the game shows its mouse cursor: the inventory, containers, barter, the map,
/// dialogue, pause and wait all do. The SDK tells mods nothing about menus, but it hands every page the cursor through
/// its hit-test hook, so the page reports when it comes and goes (hud.js, HatCursor). PlayerActivity.InDialogue is not
/// used: it is also set while NPCs nearby talk to each other.</para>
/// <para>A load forgets the cursor. The loading screen shows it, so the page reports it just before its overlay widget
/// is destroyed, and nobody is told when it goes. So on leaving the world and on every re-arm the flag is cleared and
/// the page is told to forget what it reported (cursorEpoch). Reports carry the epoch, so a late one is ignored.</para>
/// <para>Shown only once the character is in the world, and again after every load. Showing a viewport is what binds
/// it to the overlay widget's texture (CEF's Arm), and that widget only exists in gameplay.</para>
/// <para>Game to page: the whole state as one JSON message, whenever it changes and once a second regardless, so a page
/// that loaded late catches up.</para>
/// </summary>
[Service]
public sealed partial class SustenancePage(CefHost cef, IPlayers players, SustenanceState state, ILogger logger)
{
    private const string Host = "hungerandthirst";

    // Above chat's bar (0), below MESOL's card (6) and RpRoll's board (7).
    private const int HudZOrder = 2;

    // Where the gauge goes: a band across the bottom middle of the screen, 30% to 70% across, 92.5% to 96.5% down, the
    // gauge centred in it just under the game's health bar. hud.css sizes the gauge from the band's height, so it
    // follows the screen's height as the game's own HUD does, whatever the screen's shape.
    private static readonly ViewportPlacement HudPlacement = new()
    {
        AnchorMinX = 0.30f,
        AnchorMaxX = 0.70f,
        AnchorMinY = 0.925f,
        AnchorMaxY = 0.965f,
    };

    private const double KeepAliveSeconds = 1.0;

    // After the character appears, wait this long before showing: the overlay widget is spawned around the same
    // moment, and arming before it exists does nothing.
    private const double ShowDelaySeconds = 1.0;

    // Named explicitly in case the host ever switches reflection-based JSON off, as the AOT relay server does.
    private static readonly JsonSerializerOptions Json = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private string? _folder;
    private ViewportHandle _hudViewport;
    private BrowserHandle? _hudPage;
    private bool _hudEnabled = true;    // false: another mod draws hunger and thirst itself (ILocalSustenance)
    private bool _hudShown;             // the viewport is on screen (in the world, no menu)
    private bool _hudArmed;             // shown at least once since the character last appeared
    private string _lastJson = string.Empty;
    private double _lastPush = double.NegativeInfinity;
    private long _seq;
    private bool _inWorld;
    private double _showAt = double.PositiveInfinity;
    private bool _gameCursor;           // the game shows its mouse cursor, so one of its menus is open
    private long _cursorEpoch;          // bumped when the cursor state is forgotten, older reports are ignored
    private string _hiddenFor = string.Empty;   // why the bars are hidden, for the log

    private double Now => _clock.Elapsed.TotalSeconds;

    /// <summary>False keeps the bars off screen for good, for a mod that draws its own.</summary>
    public bool HudEnabled
    {
        get => _hudEnabled;
        set => _hudEnabled = value;
    }

    /// <summary>The client mod folder's web\. Set by the entry point before any service starts.</summary>
    public void UseFolder(string folder)
    {
        _folder = folder;
    }

    private void Start()
    {
        if (_folder is null)
        {
            logger.LogError("[HungerAndThirst] No web folder, the HUD is off.");
            return;
        }
        cef.RegisterFolder(Host, _folder);

        // Created hidden, so the page has long loaded before it is first shown.
        _hudViewport = cef.CreateViewport(HudZOrder);
        cef.SetPlacement(_hudViewport, HudPlacement);
        cef.SetFocusable(_hudViewport, false);
        CefBrowserInstance browser = cef.CreateBrowser();
        browser.Navigate($"readym://{Host}/hud.html");
        cef.Assign(_hudViewport, browser.Handle);
        cef.SetVisible(_hudViewport, false);
        _hudPage = browser.Handle;
        logger.LogInformation("[HungerAndThirst] Page loading (readym://{Host}/), the bars show once in the world.", Host);
    }

    private void Update()
    {
        if (_hudPage is null)
            return;

        // Each time the character (re)appears, after the first spawn or a load, the overlay may be a new widget.
        bool inWorld = players.LocalMainCharacter is not null;
        if (inWorld && !_inWorld)
            _showAt = Now + ShowDelaySeconds;
        else if (!inWorld)
        {
            if (_inWorld)
                ForgetCursor();
            _showAt = double.PositiveInfinity;
            _hudArmed = false;
            _hudShown = false;
        }
        _inWorld = inWorld;
        if (Now >= _showAt)
        {
            _showAt = double.PositiveInfinity;
            _hudArmed = true;
            ForgetCursor();
            Guard("showing the bars", () => ShowHud(true, rearm: true));
        }

        // Out of the way, viewport and all, while a game menu is up: a collapsed viewport can't take the cursor from
        // the game's menus.
        string hiddenFor = HiddenFor;
        if (hiddenFor != _hiddenFor)
        {
            logger.LogInformation("[HungerAndThirst] Bars {State}.", hiddenFor.Length == 0 ? "back" : "hidden: " + hiddenFor);
            _hiddenFor = hiddenFor;
        }
        bool wanted = _hudArmed && hiddenFor.Length == 0;
        if (wanted != _hudShown)
            Guard("showing or hiding the bars", () => ShowHud(wanted, rearm: false));

        Push(force: false);
    }

    private bool HudHidden => HiddenFor.Length > 0;

    // Why the bars step aside right now, or empty when they don't.
    private string HiddenFor => !_hudEnabled ? "turned off by another mod"
        : _gameCursor ? "menu cursor"
        : string.Empty;

    // A load wipes any menu, and the page may have reported a cursor (the loading screen's) that nobody will report
    // gone: start over, and let the page report again.
    private void ForgetCursor()
    {
        _gameCursor = false;
        _cursorEpoch++;
    }

    // Showing is what arms a viewport on the current overlay widget; hidden first when re-arming, so it forgets it
    // was ever shown.
    private void ShowHud(bool show, bool rearm)
    {
        if (rearm)
            cef.SetVisible(_hudViewport, false);
        cef.SetVisible(_hudViewport, show);
        _hudShown = show;
        if (rearm)
            logger.LogInformation("[HungerAndThirst] Bars shown.");
    }

    private void Push(bool force)
    {
        try
        {
            string json = JsonSerializer.Serialize(new
            {
                ready = state.Ready,
                hudHidden = HudHidden,
                cursorEpoch = _cursorEpoch,
                satiety = Math.Round(state.Satiety, 1),
                hydration = Math.Round(state.Hydration, 1),
                satietyRate = state.SatietyRate,
                hydrationRate = state.HydrationRate,
            }, Json);
            if (!force && json == _lastJson && Now - _lastPush < KeepAliveSeconds)
                return;
            _lastJson = json;
            _lastPush = Now;
            _seq++;
            if (_hudPage is BrowserHandle hud)
                SendHatState(hud, _seq, json);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "[HungerAndThirst] Sending the state to the page failed.");
        }
    }

    private void Guard(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "[HungerAndThirst] {What} failed.", what);
        }
    }

    // ---- game to page ----

    [SendToCef]
    public partial void SendHatState(BrowserHandle page, long seq, string json);

    // ---- page to game ----

    [ReceiveFromCef]
    private void OnHatReady(BrowserHandle page)
    {
        logger.LogInformation("[HungerAndThirst] The page loaded and is talking back.");
        Push(force: true);
    }

    /// <summary>The game started (1) or stopped (0) showing its mouse cursor, which it does exactly while one of its
    /// menus is open. A report from before the last ForgetCursor is stale and ignored.</summary>
    [ReceiveFromCef]
    private void OnHatCursor(BrowserHandle page, long shown, long epoch)
    {
        if (epoch == _cursorEpoch)
            _gameCursor = shown != 0;
    }
}
