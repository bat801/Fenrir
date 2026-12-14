using System.Runtime.InteropServices;
using Fenrir.Core.Models;

namespace Fenrir.Core.Services;

/// <summary>
/// Очищает корзину через shell32. Если корзина уже пуста, системный вызов
/// не выполняется.
/// </summary>
public sealed class WindowsRecycleBinCleaner : IRecycleBinCleaner
{
    private const int S_OK = 0;
    private const int S_FALSE = 1;
    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI = 0x00000002;
    private const uint SHERB_NOSOUND = 0x00000004;

    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    public RecycleBinCleanupResult Clean()
    {
        try
        {
            var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
            int queryHr = SHQueryRecycleBin(null, ref info);
            bool statsAvailable = queryHr == S_OK;

            if (statsAvailable && info.i64NumItems == 0)
                return new RecycleBinCleanupResult { Cleared = true };

            int hr = SHEmptyRecycleBin(
                IntPtr.Zero,
                null,
                SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);

            if (hr == S_OK || hr == S_FALSE)
            {
                bool hasStats = hr == S_OK && statsAvailable;

                return new RecycleBinCleanupResult
                {
                    Cleared = true,
                    Items = hasStats ? info.i64NumItems : 0,
                    Bytes = hasStats ? info.i64Size : 0
                };
            }

            return new RecycleBinCleanupResult
            {
                Cleared = false,
                Error = $"HRESULT 0x{hr:X8}"
            };
        }
        catch (Exception ex)
        {
            return new RecycleBinCleanupResult
            {
                Cleared = false,
                Error = ex.Message
            };
        }
    }
}
