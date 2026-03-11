using System.Diagnostics;

namespace Ivy.Windows.Wallpaper;

/// <summary>
/// Manages the lifecycle of the Ivy server process.
/// </summary>
public sealed class ServerProcess : IDisposable
{
    private readonly Process _process;

    private ServerProcess(Process process)
    {
        _process = process;
    }

    public static ServerProcess Start(string exePath, string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Path.GetFullPath(exePath),
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(exePath)),
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start process: {exePath}");

        return new ServerProcess(process);
    }

    public bool IsRunning => !_process.HasExited;

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            try
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(3000);
            }
            catch
            {
                // Best effort cleanup
            }
        }

        _process.Dispose();
    }
}
