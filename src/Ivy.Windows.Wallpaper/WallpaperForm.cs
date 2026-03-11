using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace Ivy.Windows.Wallpaper;

public sealed class WallpaperForm : Form
{
    private readonly WebView2 _webView;
    private readonly string _url;

    public WallpaperForm(string url)
    {
        _url = url;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen!.Bounds;

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
        };
        Controls.Add(_webView);
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await InitializeWebView();
        EmbedBehindDesktopIcons();
    }

    private async Task InitializeWebView()
    {
        var dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ivy-windows-wallpaper", "webview2");

        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: dataDir);
        await _webView.EnsureCoreWebView2Async(env);

        var settings = _webView.CoreWebView2.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreDefaultScriptDialogsEnabled = false;
        settings.IsZoomControlEnabled = false;

        _webView.CoreWebView2.NewWindowRequested += (_, args) => args.Handled = true;
        _webView.CoreWebView2.IsMuted = true;

        _webView.CoreWebView2.Navigate(_url);
    }

    private void EmbedBehindDesktopIcons()
    {
        var target = DesktopInterop.GetDesktopTarget();
        if (target.ParentHwnd == IntPtr.Zero)
        {
            MessageBox.Show(
                "Could not find the desktop WorkerW window.\n" +
                "The wallpaper will display as a normal window.",
                "Ivy Wallpaper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DesktopInterop.EmbedInDesktop(Handle, target);
    }

    public void ReloadPage()
    {
        if (_webView.CoreWebView2 != null)
            _webView.CoreWebView2.Reload();
    }
}
