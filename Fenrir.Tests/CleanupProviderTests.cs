using System.Runtime.Versioning;
using Fenrir.Core.Models;
using Fenrir.Core.Services;

namespace Fenrir.Tests;

[SupportedOSPlatform("windows")]
public sealed class CleanupProviderTests : IDisposable
{
    private readonly string _baseDirectory = Path.Combine(
        Path.GetTempPath(),
        "FenrirTests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public void TempProvider_CompletedReport_CopiesCountsAndWarnings()
    {
        var report = new CleanupReport
        {
            DeletedFiles = 2,
            DeletedDirectories = 1,
            SkippedEntries = 3,
            FreedBytes = 100,
            RecycleBinCleared = true
        };
        report.Warnings.Add("warning");

        var provider = new TempCleanupProvider(new FakeCleanupService(report));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal("Корзина и временные файлы", provider.Name);
        Assert.Equal(MaintenanceStepStatus.Completed, step.Status);
        Assert.Equal(2, step.DeletedFiles);
        Assert.Equal(1, step.DeletedDirectories);
        Assert.Equal(3, step.SkippedEntries);
        Assert.Equal(100L, step.FreedBytes);
        Assert.Equal(new[] { "warning" }, step.Warnings);
        Assert.Null(step.Message);
        Assert.Null(step.Error);
    }

    [Theory]
    [InlineData("access denied", "Корзина: access denied")]
    [InlineData(null, "Корзина: не удалось очистить")]
    public void TempProvider_RecycleBinFailure_AddsWarning(
        string? error,
        string expectedWarning)
    {
        var report = new CleanupReport
        {
            RecycleBinCleared = false,
            RecycleBinError = error
        };

        var provider = new TempCleanupProvider(new FakeCleanupService(report));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal(MaintenanceStepStatus.Completed, step.Status);
        Assert.Equal(new[] { expectedWarning }, step.Warnings);
    }

    [Fact]
    public void AmdProvider_MissingCache_IsSkipped()
    {
        var provider = new AmdCacheCleanupProvider(
            new AmdCacheCleanupService(Path.Combine(_baseDirectory, "missing", "AMD")));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal("Кэш AMD", provider.Name);
        Assert.Equal(MaintenanceStepStatus.Skipped, step.Status);
        Assert.Equal("Кэш AMD не найден", step.Message);
        Assert.False(step.Warnings.Any());
    }

    [Fact]
    public void AmdProvider_CleansCache_ReturnsCompleted()
    {
        string amdRoot = Path.Combine(_baseDirectory, "AMD");
        string dxCache = Path.Combine(amdRoot, "DxCache");
        Directory.CreateDirectory(dxCache);
        File.WriteAllText(Path.Combine(dxCache, "shader.bin"), new string('x', 100));

        var provider = new AmdCacheCleanupProvider(new AmdCacheCleanupService(amdRoot));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal(MaintenanceStepStatus.Completed, step.Status);
        Assert.Equal(1, step.DeletedFiles);
        Assert.Equal(100L, step.FreedBytes);
    }

    [Fact]
    public void CrashDumpProvider_MissingTargets_IsSkipped()
    {
        var provider = new CrashDumpCleanupProvider(new CrashDumpCleanupService(
            new[] { Path.Combine(_baseDirectory, "missing") },
            Array.Empty<string>()));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal("Дампы падений", provider.Name);
        Assert.Equal(MaintenanceStepStatus.Skipped, step.Status);
        Assert.Equal("Дампы падений не найдены", step.Message);
    }

    [Fact]
    public void CrashDumpProvider_CleansTargets_ReturnsCompleted()
    {
        string directory = Path.Combine(_baseDirectory, "CrashDumps");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "app.dmp"), new string('d', 64));

        var provider = new CrashDumpCleanupProvider(new CrashDumpCleanupService(
            new[] { directory },
            Array.Empty<string>()));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal(MaintenanceStepStatus.Completed, step.Status);
        Assert.Equal(1, step.DeletedFiles);
        Assert.Equal(64L, step.FreedBytes);
    }

    [Fact]
    public void WerProvider_MissingTargets_IsSkipped()
    {
        var provider = new WerCleanupProvider(new WerCleanupService(
            new[] { Path.Combine(_baseDirectory, "missing") }));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal("Отчёты об ошибках Windows", provider.Name);
        Assert.Equal(MaintenanceStepStatus.Skipped, step.Status);
        Assert.Equal("Отчёты об ошибках не найдены", step.Message);
    }

    [Fact]
    public void WerProvider_CleansTargets_ReturnsCompleted()
    {
        string directory = Path.Combine(_baseDirectory, "WER", "ReportQueue");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "report.wer"), new string('w', 32));

        var provider = new WerCleanupProvider(new WerCleanupService(new[] { directory }));

        MaintenanceStepResult step = provider.Run();

        Assert.Equal(MaintenanceStepStatus.Completed, step.Status);
        Assert.Equal(1, step.DeletedFiles);
        Assert.Equal(32L, step.FreedBytes);
    }

    private sealed class FakeCleanupService : ICleanupService
    {
        private readonly CleanupReport _report;

        public FakeCleanupService(CleanupReport report)
        {
            _report = report;
        }

        public CleanupReport Clean() => _report;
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
