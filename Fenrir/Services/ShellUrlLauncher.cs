using System.Diagnostics;

namespace Fenrir.Core.Services;

/// <summary>
/// Открывает URL через оболочку Windows, то есть в браузере по умолчанию.
/// </summary>
public sealed class ShellUrlLauncher : IUrlLauncher
{
    public void Open(string url)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true
        });
    }
}
