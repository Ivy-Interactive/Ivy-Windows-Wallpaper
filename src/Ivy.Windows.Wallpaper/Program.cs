using Microsoft.Win32;

namespace Ivy.Windows.Wallpaper;

static class Program
{
    private static readonly string AppDataDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ivy-windows-wallpaper");

    private static readonly string InstalledAppsDir = Path.Combine(AppDataDir, "apps");

    private const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RegistryValueName = "IvyWindowsWallpaper";

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 0)
            return PrintUsage();

        var command = args[0].ToLowerInvariant();
        var remaining = args[1..];

        return command switch
        {
            "run" => Run(remaining),
            "install" => Install(remaining),
            "uninstall" => Uninstall(),
            _ => PrintUsage()
        };
    }

    static int Run(string[] args)
    {
        var (exePath, exeArgs, port) = ParseExeArgs(args);

        if (exePath is null)
        {
            Console.Error.WriteLine("Usage: ivy-windows-wallpaper run <path-to-exe> [-- args...]");
            return 1;
        }

        if (!File.Exists(exePath))
        {
            Console.Error.WriteLine($"File not found: {exePath}");
            return 1;
        }

        if (port is null)
        {
            Console.Error.WriteLine("No --port found in arguments. The Ivy app must be started with --port <number>.");
            return 1;
        }

        ApplicationConfiguration.Initialize();

        var url = $"http://localhost:{port}";
        using var serverProcess = ServerProcess.Start(exePath, exeArgs);
        var form = new WallpaperForm(url);
        using var tray = new TrayController(form, serverProcess);

        Application.Run(form);
        return 0;
    }

    static int Install(string[] args)
    {
        var (exePath, exeArgs, port) = ParseExeArgs(args);

        if (exePath is null)
        {
            Console.Error.WriteLine("Usage: ivy-windows-wallpaper install <path-to-exe> [-- args...]");
            return 1;
        }

        if (!File.Exists(exePath))
        {
            Console.Error.WriteLine($"File not found: {exePath}");
            return 1;
        }

        if (port is null)
        {
            Console.Error.WriteLine("No --port found in arguments. The Ivy app must be started with --port <number>.");
            return 1;
        }

        // Copy the exe (and everything in its directory) to the managed apps folder
        var exeDir = Path.GetDirectoryName(Path.GetFullPath(exePath))!;
        var targetDir = Path.Combine(InstalledAppsDir, "current");

        if (Directory.Exists(targetDir))
            Directory.Delete(targetDir, recursive: true);

        CopyDirectory(exeDir, targetDir);

        var installedExePath = Path.Combine(targetDir, Path.GetFileName(exePath));
        Console.WriteLine($"Installed to: {targetDir}");

        // Build the run command that will be used for startup
        var toolPath = Environment.ProcessPath!;
        var runArgs = $"run \"{installedExePath}\" -- {string.Join(" ", exeArgs)}";

        // Register in Windows startup
        using (var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: true))
        {
            key?.SetValue(RegistryValueName, $"\"{toolPath}\" {runArgs}");
        }
        Console.WriteLine("Registered for startup with Windows.");

        // Now run it
        Console.WriteLine("Starting wallpaper...");
        return Run(["\"" + installedExePath + "\"", "--", .. exeArgs]);
    }

    static int Uninstall()
    {
        // Remove startup registry entry
        using (var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, writable: true))
        {
            if (key?.GetValue(RegistryValueName) != null)
            {
                key.DeleteValue(RegistryValueName);
                Console.WriteLine("Removed from Windows startup.");
            }
        }

        // Remove installed app files
        var targetDir = Path.Combine(InstalledAppsDir, "current");
        if (Directory.Exists(targetDir))
        {
            Directory.Delete(targetDir, recursive: true);
            Console.WriteLine($"Removed installed app: {targetDir}");
        }

        // Remove webview2 data
        var webviewDir = Path.Combine(AppDataDir, "webview2");
        if (Directory.Exists(webviewDir))
        {
            try
            {
                Directory.Delete(webviewDir, recursive: true);
                Console.WriteLine("Removed WebView2 data.");
            }
            catch
            {
                Console.WriteLine($"Could not remove WebView2 data (may be locked): {webviewDir}");
            }
        }

        Console.WriteLine("Uninstalled.");
        return 0;
    }

    static (string? exePath, string[] exeArgs, int? port) ParseExeArgs(string[] args)
    {
        if (args.Length == 0)
            return (null, [], null);

        // Strip wrapping quotes from exe path (from install passing quoted path)
        var exePath = args[0].Trim('"');
        var exeArgs = Array.Empty<string>();

        // Find "--" separator
        var separatorIndex = Array.IndexOf(args, "--");
        if (separatorIndex >= 0 && separatorIndex + 1 < args.Length)
            exeArgs = args[(separatorIndex + 1)..];

        // Extract --port from exe args
        int? port = null;
        for (int i = 0; i < exeArgs.Length - 1; i++)
        {
            if (exeArgs[i] == "--port" && int.TryParse(exeArgs[i + 1], out var p))
            {
                port = p;
                break;
            }
        }

        return (exePath, exeArgs, port);
    }

    static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in Directory.GetFiles(source))
        {
            var targetFile = Path.Combine(destination, Path.GetFileName(file));
            File.Copy(file, targetFile, overwrite: true);
        }

        foreach (var dir in Directory.GetDirectories(source))
        {
            var targetSubDir = Path.Combine(destination, Path.GetFileName(dir));
            CopyDirectory(dir, targetSubDir);
        }
    }

    static int PrintUsage()
    {
        Console.WriteLine("""
            ivy-windows-wallpaper - Display an Ivy app as your desktop wallpaper

            Usage:
              ivy-windows-wallpaper run <path-to-exe> -- --port <port> [other args...]
              ivy-windows-wallpaper install <path-to-exe> -- --port <port> [other args...]
              ivy-windows-wallpaper uninstall

            Commands:
              run        Launch the Ivy app and display it as desktop wallpaper
              install    Copy the app, register for startup, and run immediately
              uninstall  Remove the installed app, startup entry, and data

            The target exe must be a self-contained Ivy application that starts
            an HTTP server on the specified --port.
            """);
        return 1;
    }
}
