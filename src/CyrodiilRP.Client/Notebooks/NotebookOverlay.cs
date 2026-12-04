using CyrodiilRP.Client.Pages;
using ReadyM.Cef;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Notebooks;

[Service]
internal sealed partial class NotebookOverlay(CefHost cef, WebPages pages, PageInput pageInput, RpcHandlers rpc, PageLocale locale)
{
    private const string PageName = "notebook";

    private PageWindow? _window;

    // Another page taking the input closes the window, so the server stops sending it the notebooks.
    private PageWindow Window => _window ??= new PageWindow(
        new OverlayPage(pages, locale, PageName, WebPages.NotebookLayer, SendLocale),
        cef, pageInput, SendState, SendClosed, lost: rpc.SendNotebookClose);

    private void Start()
    {
        rpc.NotebookChanged += Window.Deliver;
        rpc.NotebookAnswered += OnAnswered;
        rpc.NotebookClosed += Window.Close;
        locale.Changed += Window.ApplyLocale;
    }

    private void Stop()
    {
        rpc.NotebookChanged -= Window.Deliver;
        rpc.NotebookAnswered -= OnAnswered;
        rpc.NotebookClosed -= Window.Close;
        locale.Changed -= Window.ApplyLocale;
        Window.Close();
    }

    private void OnAnswered(string text, bool done)
    {
        if (Window.ShownBrowser is { } browser)
            SendAnswer(browser, text, done);
    }

    [ReceiveFromCef]
    private void OnNotebookReady(BrowserHandle browser) => Window.MarkReady(browser);

    [ReceiveFromCef]
    private void OnNotebookOpen(BrowserHandle browser, long notebook) => rpc.SendNotebookOpen(notebook);

    [ReceiveFromCef]
    private void OnNotebookCreate(BrowserHandle browser, string title) => rpc.SendNotebookCreate(title);

    [ReceiveFromCef]
    private void OnNotebookWrite(BrowserHandle browser, long notebook, string text) => rpc.SendNotebookWrite(notebook, text);

    // Esc or the close button on the page.
    [ReceiveFromCef]
    private void OnNotebookClose(BrowserHandle browser)
    {
        Window.Close();
        rpc.SendNotebookClose();
    }

    [SendToCef]
    private partial void SendLocale(BrowserHandle browser, string locale);

    [SendToCef]
    private partial void SendState(BrowserHandle browser, string json);

    [SendToCef]
    private partial void SendAnswer(BrowserHandle browser, string text, bool done);

    [SendToCef]
    private partial void SendClosed(BrowserHandle browser);
}
