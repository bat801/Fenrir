using Fenrir.Core.Models;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;
using Fenrir.Core.Utilities;

namespace Fenrir.Tests;

public sealed class CleanupSkillTests
{
    [Fact]
    public async Task ExecuteAsync_Changes_ReportsCountsSizeAndRecycleBin()
    {
        var skill = new CleanupSkill(new FakeCleanupService(new CleanupReport
        {
            DeletedFiles = 2,
            DeletedDirectories = 1,
            SkippedEntries = 3,
            FreedBytes = 1536,
            RecycleBinCleared = true
        }));

        CommandResult result = await skill.ExecuteAsync("очисти мусор");

        Assert.True(result.Success);
        Assert.Equal(
            "Очистка завершена. Удалено 2 файла и 1 папка, " +
            $"освобождено {ByteSizeFormatter.Format(1536)}. " +
            "Пропущено 3 объекта: занятые или недоступные. " +
            "Корзина очищена.",
            result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_RecycleBinFailed_ReportsReason()
    {
        var skill = new CleanupSkill(new FakeCleanupService(new CleanupReport
        {
            DeletedFiles = 1,
            FreedBytes = 1024,
            RecycleBinCleared = false,
            RecycleBinError = "access denied"
        }));

        CommandResult result = await skill.ExecuteAsync("очисти мусор");

        Assert.True(result.Success);
        Assert.Contains("Удалено 1 файл", result.Message);
        Assert.Contains(
            "Корзину очистить не удалось: access denied.",
            result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_OnlyRecycleBinCleared_ReportsSuccess()
    {
        var skill = new CleanupSkill(new FakeCleanupService(new CleanupReport
        {
            RecycleBinCleared = true
        }));

        CommandResult result = await skill.ExecuteAsync("очисти мусор");

        Assert.True(result.Success);
        Assert.Contains("Удалено 0 файлов и 0 папок", result.Message);
        Assert.Contains("Корзина очищена.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_NothingRemoved_ReturnsFailure()
    {
        var skill = new CleanupSkill(new FakeCleanupService(new CleanupReport
        {
            RecycleBinCleared = false,
            RecycleBinError = "нет доступа"
        }));

        CommandResult result = await skill.ExecuteAsync("очисти мусор");

        Assert.False(result.Success);
        Assert.StartsWith("Очистка завершена.", result.Message);
        Assert.Contains(
            "Корзину очистить не удалось: нет доступа.",
            result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_FolderOnlyChanges_ReturnsSuccess()
    {
        var skill = new CleanupSkill(new FakeCleanupService(new CleanupReport
        {
            DeletedDirectories = 2,
            FreedBytes = 2048,
            RecycleBinCleared = true
        }));

        CommandResult result = await skill.ExecuteAsync("очисти мусор");

        Assert.True(result.Success);
        Assert.Contains("Удалено 0 файлов и 2 папки", result.Message);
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
}
