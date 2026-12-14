using Fenrir.Core.Models;

namespace Fenrir.Core.Services;

public sealed class CleanupService : ICleanupService
{
    private readonly IReadOnlyList<string> _tempRoots;
    private readonly IRecycleBinCleaner _recycleBin;

    public CleanupService()
        : this(GetTempRoots(), new WindowsRecycleBinCleaner())
    {
    }

    internal CleanupService(
        IEnumerable<string> tempRoots,
        IRecycleBinCleaner recycleBin)
    {
        ArgumentNullException.ThrowIfNull(tempRoots);
        ArgumentNullException.ThrowIfNull(recycleBin);

        _tempRoots = tempRoots
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        _recycleBin = recycleBin;
    }

    public CleanupReport Clean()
    {
        var report = new CleanupReport();

        ApplyRecycleBinResult(report);

        foreach (var root in _tempRoots)
        {
            if (!TryValidateTempRoot(root, out var fullRoot))
            {
                report.Warnings.Add($"Пропущена небезопасная папка: {root}");
                continue;
            }

            try
            {
                var stats = CleanDirectoryContents(fullRoot);
                report.DeletedFiles += stats.DeletedFiles;
                report.DeletedDirectories += stats.DeletedDirectories;
                report.SkippedEntries += stats.SkippedEntries;
                report.FreedBytes += stats.FreedBytes;
            }
            catch (Exception ex) when (FileSystemCleaner.IsExpectedCleanupError(ex))
            {
                report.SkippedEntries++;
                report.Warnings.Add($"Не удалось очистить {fullRoot}: {ex.Message}");
            }
        }

        return report;
    }

    internal CleanupStats CleanDirectoryContents(string root)
    {
        if (!TryValidateTempRoot(root, out var fullRoot))
            throw new ArgumentException("Небезопасный путь для очистки.", nameof(root));

        return FileSystemCleaner.CleanDirectoryContents(fullRoot);
    }

    internal static bool TryValidateTempRoot(string path, out string fullPath)
    {
        if (!CleanupPathValidator.TryNormalizeDirectory(path, out fullPath))
            return false;

        return CleanupPathValidator.HasLeafName(fullPath, "Temp");
    }

    private void ApplyRecycleBinResult(CleanupReport report)
    {
        RecycleBinCleanupResult result = _recycleBin.Clean();

        if (!result.Cleared)
        {
            report.RecycleBinError = result.Error;
            return;
        }

        report.RecycleBinCleared = true;
        report.RecycleBinItems = result.Items;
        report.RecycleBinBytes = result.Bytes;
        report.DeletedFiles += (int)Math.Min(result.Items, int.MaxValue);
        report.FreedBytes += result.Bytes;
    }

    private static IEnumerable<string> GetTempRoots()
    {
        var roots = new List<string>();

        var windowsPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrWhiteSpace(windowsPath))
            roots.Add(Path.Combine(windowsPath, "Temp"));

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
            roots.Add(Path.Combine(localAppData, "Temp"));

        return roots.Distinct(StringComparer.OrdinalIgnoreCase);
    }
}
