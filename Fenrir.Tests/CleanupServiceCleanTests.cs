using System.Runtime.Versioning;
using Fenrir.Core.Models;
using Fenrir.Core.Services;

namespace Fenrir.Tests;

[SupportedOSPlatform("windows")]
public sealed class CleanupServiceCleanTests : IDisposable
{
    private readonly string _baseDirectory = Path.Combine(
        Path.GetTempPath(),
        "FenrirTests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public void Clean_AppliesRecycleBinStatistics()
    {
        var recycleBin = new FakeRecycleBin
        {
            Result = new RecycleBinCleanupResult
            {
                Cleared = true,
                Items = 5,
                Bytes = 2048
            }
        };

        var service = new CleanupService(Array.Empty<string>(), recycleBin);

        CleanupReport report = service.Clean();

        Assert.True(report.RecycleBinCleared);
        Assert.Equal(5L, report.RecycleBinItems);
        Assert.Equal(2048L, report.RecycleBinBytes);
        Assert.Equal(5, report.DeletedFiles);
        Assert.Equal(2048L, report.FreedBytes);
        Assert.Null(report.RecycleBinError);
        Assert.True(report.HasChanges);
    }

    [Fact]
    public void Clean_RecycleBinFailure_RecordsErrorAndIgnoresStats()
    {
        var recycleBin = new FakeRecycleBin
        {
            Result = new RecycleBinCleanupResult
            {
                Cleared = false,
                Error = "access denied",
                Items = 10,
                Bytes = 4096
            }
        };

        var service = new CleanupService(Array.Empty<string>(), recycleBin);

        CleanupReport report = service.Clean();

        Assert.False(report.RecycleBinCleared);
        Assert.Equal("access denied", report.RecycleBinError);
        Assert.Equal(0L, report.RecycleBinItems);
        Assert.Equal(0L, report.RecycleBinBytes);
        Assert.Equal(0, report.DeletedFiles);
        Assert.Equal(0L, report.FreedBytes);
        Assert.False(report.HasChanges);
    }

    [Fact]
    public void Clean_CleansEveryTempRootAndKeepsFolders()
    {
        string firstRoot = Path.Combine(_baseDirectory, "Temp");
        string secondRoot = Path.Combine(_baseDirectory, "Second", "Temp");
        Directory.CreateDirectory(firstRoot);
        Directory.CreateDirectory(secondRoot);

        File.WriteAllText(Path.Combine(firstRoot, "a.txt"), new string('a', 100));
        string nested = Path.Combine(firstRoot, "sub");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "b.txt"), new string('b', 50));
        File.WriteAllText(Path.Combine(secondRoot, "c.txt"), new string('c', 20));

        var service = new CleanupService(
            new[] { firstRoot, secondRoot },
            new FakeRecycleBin { Result = new RecycleBinCleanupResult { Cleared = false, Error = "skip" } });

        CleanupReport report = service.Clean();

        Assert.Equal(3, report.DeletedFiles);
        Assert.Equal(1, report.DeletedDirectories);
        Assert.Equal(170L, report.FreedBytes);
        Assert.True(Directory.Exists(firstRoot));
        Assert.True(Directory.Exists(secondRoot));
        Assert.Empty(Directory.EnumerateFileSystemEntries(firstRoot));
        Assert.Empty(Directory.EnumerateFileSystemEntries(secondRoot));
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void Clean_UnsafeRoot_AddsWarningAndStillCleansSafeRoots()
    {
        string unsafeRoot = Path.Combine(_baseDirectory, "NotTemp");
        string safeRoot = Path.Combine(_baseDirectory, "Temp");
        Directory.CreateDirectory(unsafeRoot);
        Directory.CreateDirectory(safeRoot);

        string keepFile = Path.Combine(unsafeRoot, "keep.txt");
        File.WriteAllText(keepFile, "keep");
        File.WriteAllText(Path.Combine(safeRoot, "delete.txt"), "delete");

        var service = new CleanupService(
            new[] { unsafeRoot, safeRoot },
            new FakeRecycleBin());

        CleanupReport report = service.Clean();

        Assert.True(File.Exists(keepFile));
        Assert.False(File.Exists(Path.Combine(safeRoot, "delete.txt")));
        Assert.Equal(1, report.DeletedFiles);
        Assert.Single(report.Warnings);
        Assert.Contains(
            report.Warnings,
            warning => warning.Contains("небезопасная", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Clean_ClampsRecycleBinItemCount()
    {
        var recycleBin = new FakeRecycleBin
        {
            Result = new RecycleBinCleanupResult
            {
                Cleared = true,
                Items = (long)int.MaxValue + 10,
                Bytes = 1
            }
        };

        var service = new CleanupService(Array.Empty<string>(), recycleBin);

        CleanupReport report = service.Clean();

        Assert.Equal(int.MaxValue, report.DeletedFiles);
        Assert.Equal(1L, report.FreedBytes);
    }

    private sealed class FakeRecycleBin : IRecycleBinCleaner
    {
        public RecycleBinCleanupResult Result { get; set; } =
            new() { Cleared = true };

        public RecycleBinCleanupResult Clean() => Result;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_baseDirectory))
                Directory.Delete(_baseDirectory, recursive: true);
        }
        catch
        {
        }
    }
}
