using System.Runtime.InteropServices;

namespace Fenrir.Core.App;

/// <summary>Показ и скрытие окна консоли из меню трея.</summary>
public static class ConsoleWindow
{
    private const int SwHide = 0;
    private const int SwRestore = 9;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public static void Show()
    {
        IntPtr handle = GetConsoleWindow();

        if (handle == IntPtr.Zero)
            return;

        ShowWindow(handle, SwRestore);
        SetForegroundWindow(handle);
    }

    public static void Hide()
    {
        IntPtr handle = GetConsoleWindow();

        if (handle != IntPtr.Zero)
            ShowWindow(handle, SwHide);
    }
}
