using System.Runtime.Versioning;
using Fenrir.Core.Models;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;
using Fenrir.Core.Utilities;

namespace Fenrir.Tests;

[SupportedOSPlatform("windows")]
public sealed class CleanupSkillsTests : IDisposable
{
    private readonly string _baseDirectory = Path.Combine(
        Path.GetTempPath(),
        "FenrirTests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public void AmdCacheSkill_RequiresConfirmationAndSupportsExpectedPhrases()
    {
        var skill = new AmdCacheSkill();

        Assert.True(skill.RequiresConfirmation);
        Assert.False(string.IsNullOrWhiteSpace(skill.ConfirmationPrompt));
        Assert.Contains(skill.Triggers, trigger => trigger.Phrase == "очисти кэш");
        Assert.Contains(skill.Triggers, trigger => trigger.Phrase == "очисти кэш амд");
        Assert.Contains(skill.Triggers, trigger => trigger.Phrase == "очисти кэш видеокарты");
    }

    [Fact]
    public async Task AmdCacheSkill_ReportsMissingCacheWithoutFailure()
    {
        var service = new AmdCacheCleanupService(Path.Combine(_baseDirectory, "AMD"));
        var skill = new AmdCacheSkill(service);

        var result = await skill.ExecuteAsync("очисти кэш");

        Assert.True(result.Success);
        Assert.Contains("не найден", result.Message);
        Assert.False(string.IsNullOrWhiteSpace(result.SpeechMessage));
    }

    [Fact]
    public async Task AmdCacheSkill_DoesNotTouchCacheForBrowserRequest()
    {
        string amdRoot = Path.Combine(_baseDirectory, "AMD");
        string dxCache = Path.Combine(amdRoot, "DxCache");
        Directory.CreateDirectory(dxCache);
        string cacheFile = Path.Combine(dxCache, "shader.bin");
        File.WriteAllText(cacheFile, "shader");

        var skill = new AmdCacheSkill(new AmdCacheCleanupService(amdRoot));

        var result = await skill.ExecuteAsync("очисти кэш браузера");

        Assert.False(result.Success);
        Assert.Contains("только кэш AMD", result.Message);
        Assert.True(File.Exists(cacheFile));
    }

    [Fact]
    public async Task AmdCacheSkill_ReportsEmptyCache()
    {
        string amdRoot = Path.Combine(_baseDirectory, "AMD");
        Directory.CreateDirectory(amdRoot);
        var skill = new AmdCacheSkill(new AmdCacheCleanupService(amdRoot));

        var result = await skill.ExecuteAsync("очисти кэш амд");

        Assert.True(result.Success);
        Assert.Equal("Кэш AMD уже пуст.", result.Message);
        Assert.Equal("Кэш AMD уже пуст.", result.SpeechMessage);
    }

    [Fact]
    public async Task AmdCacheSkill_ReportsDeletedFilesFoldersAndSize()
    {
        string amdRoot = Path.Combine(_baseDirectory, "AMD");
        string dxCache = Path.Combine(amdRoot, "DxCache");
        Directory.CreateDirectory(dxCache);
        File.WriteAllText(Path.Combine(dxCache, "shader.bin"), new string('x', 2048));

        string nested = Path.Combine(dxCache, "sub");
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "nested.bin"), new string('y', 1024));

        var skill = new AmdCacheSkill(new AmdCacheCleanupService(amdRoot));

        var result = await skill.ExecuteAsync("очисти кэш амд");

        Assert.True(result.Success);
        Assert.Contains("Удалено 2 файла и 1 папка", result.Message);
        Assert.Contains(
            $"освобождено {ByteSizeFormatter.Format(3072)}",
            result.Message);
        Assert.Contains("Кэш AMD очищен", result.SpeechMessage);
        Assert.Contains(
            $"Освобождено {ByteSizeFormatter.Format(3072)}",
            result.SpeechMessage);
    }

    [Fact]
    public async Task AmdCacheSkill_ReportsSkippedEntriesAndStillSucceeds()
    {
        string amdRoot = Path.Combine(_baseDirectory, "AMD");
        string dxCache = Path.Combine(amdRoot, "DxCache");
        Directory.CreateDirectory(dxCache);
        File.WriteAllText(Path.Combine(dxCache, "delete.bin"), "12345");
        string lockedFile = Path.Combine(dxCache, "locked.bin");
        File.WriteAllText(lockedFile, "locked");

        var skill = new AmdCacheSkill(new AmdCacheCleanupService(amdRoot));

        using (var stream = new FileStream(
                   lockedFile,
                   FileMode.Open,
                   FileAccess.Read,
                   FileShare.None))
        {
            var result = await skill.ExecuteAsync("очисти кэш амд");

            Assert.True(result.Success);
            Assert.Contains("Удалено 1 файл", result.Message);
            Assert.Contains("Пропущено 1 объект", result.Message);
            Assert.Contains("Пропущено 1 объект", result.SpeechMessage);
        }
    }

    [Fact]
    public async Task AmdCacheSkill_AllEntriesSkipped_ReturnsFailure()
    {
        string amdRoot = Path.Combine(_baseDirectory, "AMD");
        string dxCache = Path.Combine(amdRoot, "DxCache");
        Directory.CreateDirectory(dxCache);
        string lockedFile = Path.Combine(dxCache, "locked.bin");
        File.WriteAllText(lockedFile, "locked");

        var skill = new AmdCacheSkill(new AmdCacheCleanupService(amdRoot));

        using (var stream = new FileStream(
                   lockedFile,
                   FileMode.Open,
                   FileAccess.Read,
                   FileShare.None))
        {
            var result = await skill.ExecuteAsync("очисти кэш амд");

            Assert.False(result.Success);
            Assert.Contains("не удалось очистить", result.Message);
            Assert.Contains("1 объект", result.Message);
            Assert.Equal(result.Message, result.SpeechMessage);
        }
    }

    [Fact]
    public void DeepCleanSkill_RequiresConfirmationAndSupportsExpectedPhrases()
    {
        var skill = new DeepCleanSkill();

        Assert.True(skill.RequiresConfirmation);
        Assert.Contains(skill.Triggers, trigger => trigger.DisplayPhrase == "генеральн* уборк*");
        Assert.Contains(skill.Triggers, trigger => trigger.DisplayPhrase == "полн* уборк*");
        Assert.Contains(skill.Triggers, trigger => trigger.DisplayPhrase == "очисти всё");
        Assert.Contains(skill.Triggers, trigger => trigger.DisplayPhrase == "приберись");
    }

    [Fact]
    public void DeepCleanSkill_ConfirmationMentionsEveryTarget()
    {
        var skill = new DeepCleanSkill();

        Assert.Contains("корзину", skill.ConfirmationPrompt);
        Assert.Contains("временные файлы", skill.ConfirmationPrompt);
        Assert.Contains("кэш AMD", skill.ConfirmationPrompt);
        Assert.Contains("дампы", skill.ConfirmationPrompt);
        Assert.Contains("отчёты", skill.ConfirmationPrompt);
    }

    [Fact]
    public async Task DeepCleanSkill_AggregatesResultsAndReportsFailedSteps()
    {
        var maintenance = new MaintenanceService(new ICleanupProvider[]
        {
            new FakeProvider("Кэш AMD", () => new MaintenanceStepResult
            {
                Name = "Кэш AMD",
                DeletedFiles = 2,
                FreedBytes = 1024
            }),
            new FakeProvider("Отчёты", () => throw new InvalidOperationException("access denied"))
        });

        var skill = new DeepCleanSkill(maintenance);

        var result = await skill.ExecuteAsync("генеральная уборка");

        Assert.False(result.Success);
        Assert.Contains("Удалено 2 файла", result.Message);
        Assert.Contains("Не удалось выполнить 1 шаг", result.Message);
        Assert.False(string.IsNullOrWhiteSpace(result.SpeechMessage));
    }

    [Fact]
    public async Task DeepCleanSkill_NoChanges_ReportsNothingToDelete()
    {
        var maintenance = new MaintenanceService(new ICleanupProvider[]
        {
            new FakeProvider("Кэш AMD", () => new MaintenanceStepResult
            {
                Name = "Кэш AMD"
            })
        });

        var skill = new DeepCleanSkill(maintenance);

        var result = await skill.ExecuteAsync("генеральная уборка");

        Assert.True(result.Success);
        Assert.Contains("Генеральная уборка завершена. Время:", result.Message);
        Assert.Contains("Удалять было нечего.", result.Message);
        Assert.Contains("Удалять было нечего.", result.SpeechMessage);
        Assert.DoesNotContain("Пропущено", result.Message);
    }

    [Fact]
    public async Task DeepCleanSkill_ReportsFoldersAndSkippedEntries()
    {
        var maintenance = new MaintenanceService(new ICleanupProvider[]
        {
            new FakeProvider("Кэш AMD", () => new MaintenanceStepResult
            {
                Name = "Кэш AMD",
                DeletedFiles = 1,
                DeletedDirectories = 2,
                SkippedEntries = 3,
                FreedBytes = 2048
            })
        });

        var skill = new DeepCleanSkill(maintenance);

        var result = await skill.ExecuteAsync("генеральная уборка");

        Assert.True(result.Success);
        Assert.Contains(
            $"Удалено 1 файл и 2 папки, освобождено {ByteSizeFormatter.Format(2048)}.",
            result.Message);
        Assert.Contains("Пропущено 3 объекта.", result.Message);
        Assert.Contains(
            $"Освобождено {ByteSizeFormatter.Format(2048)}, удалено 1 файл.",
            result.SpeechMessage);
        Assert.Contains("Пропущено 3 объекта.", result.SpeechMessage);
    }

    [Fact]
    public async Task DeepCleanSkill_FailedStep_PrefersFailureSpeech()
    {
        var maintenance = new MaintenanceService(new ICleanupProvider[]
        {
            new FakeProvider("Отчёты", () => throw new InvalidOperationException("access denied")),
            new FakeProvider("Кэш AMD", () => new MaintenanceStepResult
            {
                Name = "Кэш AMD",
                DeletedFiles = 1,
                SkippedEntries = 1,
                FreedBytes = 1024
            })
        });

        var skill = new DeepCleanSkill(maintenance);

        var result = await skill.ExecuteAsync("генеральная уборка");

        Assert.False(result.Success);
        Assert.Contains("Не удалось выполнить 1 шаг.", result.Message);
        Assert.Contains("Пропущено 1 объект.", result.Message);
        Assert.Contains("Некоторые шаги не удались", result.SpeechMessage);
        Assert.DoesNotContain("Пропущено", result.SpeechMessage);
    }

    private sealed class FakeProvider : ICleanupProvider
    {
        private readonly Func<MaintenanceStepResult> _run;

        public FakeProvider(string name, Func<MaintenanceStepResult> run)
        {
            Name = name;
            _run = run;
        }

        public string Name { get; }

        public MaintenanceStepResult Run() => _run();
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
