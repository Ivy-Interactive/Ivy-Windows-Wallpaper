namespace Ivy.Windows.Wallpaper;

public sealed class TrayController : IDisposable
{
    private readonly NotifyIcon _trayIcon;

    public TrayController(WallpaperForm form, ServerProcess serverProcess)
    {
        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("Reload", null, (_, _) => form.ReloadPage());
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Exit", null, (_, _) =>
        {
            serverProcess.Dispose();
            Application.Exit();
        });

        _trayIcon = new NotifyIcon
        {
            Text = "Ivy Wallpaper",
            Icon = SystemIcons.Application,
            ContextMenuStrip = contextMenu,
            Visible = true,
        };
    }

    public void Dispose()
    {
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }
}
