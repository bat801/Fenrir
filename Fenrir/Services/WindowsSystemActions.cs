using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fenrir.Core.Services;

/// <summary>
/// Системные действия Windows: shutdown.exe, диспетчер задач, блокировка
/// рабочей станции и мультимедийные клавиши громкости.
/// </summary>
public sealed class WindowsSystemActions : ISystemActions
{
    private const byte VkVolumeMute = 0xAD;
    private const byte VkVolumeDown = 0xAE;
    private const byte VkVolumeUp = 0xAF;

    private const uint KeyEventExtendedKey = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;

    public void Shutdown(int delaySeconds) => RunShutdown("/s", delaySeconds);

    public void Restart(int delaySeconds) => RunShutdown("/r", delaySeconds);

    public void CancelShutdown() => Process.Start("shutdown", "/a");

    public void Hibernate() => Process.Start("shutdown", "/h");

    public void OpenTaskManager()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "taskmgr.exe",
            UseShellExecute = true,
            Verb = "runas"
        });
    }

    public bool LockWorkstation() => LockWorkStationNative();

    public void PressVolumeKey(VolumeKey key, int presses)
    {
        byte keyCode = key switch
        {
            VolumeKey.Up => VkVolumeUp,
            VolumeKey.Down => VkVolumeDown,
            VolumeKey.Mute => VkVolumeMute,
            _ => throw new ArgumentOutOfRangeException(nameof(key))
        };

        for (int i = 0; i < presses; i++)
        {
            keybd_event(keyCode, 0, KeyEventExtendedKey, UIntPtr.Zero);
            Thread.Sleep(50);
            keybd_event(keyCode, 0, KeyEventExtendedKey | KeyEventKeyUp, UIntPtr.Zero);

            if (key != VolumeKey.Mute)
                Thread.Sleep(50);
        }
    }

    private static void RunShutdown(string flag, int delaySeconds)
        => Process.Start("shutdown", $"{flag} /t {delaySeconds}");

    [DllImport("user32.dll")]
    private static extern void keybd_event(
        byte bVk,
        byte bScan,
        uint dwFlags,
        UIntPtr dwExtraInfo);

    [DllImport("user32.dll", EntryPoint = "LockWorkStation")]
    private static extern bool LockWorkStationNative();
}
