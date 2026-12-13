using System.Text.Json;
using Fenrir.Core.Configuration;

namespace Fenrir.Tests;

public sealed class ConfigLoaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "FenrirConfigTests",
        Guid.NewGuid().ToString("N"));

    public ConfigLoaderTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void Load_MissingDefaultFile_CreatesDefaults()
    {
        string path = Path.Combine(_directory, "nested", "config.json");

        ConfigLoadResult result = ConfigLoader.Load(
            Array.Empty<string>(),
            defaultPath: path);

        Assert.True(result.WasCreated);
        Assert.False(result.UsedExplicitPath);
        Assert.True(File.Exists(path));
        Assert.Empty(result.Warnings);

        Assert.Equal("small", result.Config.Recognition.Model);
        Assert.True(result.Config.Recognition.UsePersistentWorker);
        Assert.Equal(100, result.Config.Speech.Volume);

        string json = File.ReadAllText(path);
        Assert.Contains("\"recognition\"", json);
        Assert.Contains("\"pythonPath\": null", json);
        Assert.Contains("\"startupTimeoutSeconds\": 300", json);
    }

    [Fact]
    public void Load_ValidOverridesWithCommentsAndTrailingCommas_AppliesValues()
    {
        string path = WriteConfig(
            """
            {
              // пользовательские настройки
              "recognition": {
                "model": "base",
                "usePersistentWorker": false,
                "startupTimeoutSeconds": 120,
                "requestTimeoutSeconds": 60,
              },
              "speech": { "voice": "Irina", "rate": 2, "volume": 80 },
              "system": { "shutdownDelaySeconds": 30, "volumeStepPercent": 6 },
            }
            """);

        ConfigLoadResult result = ConfigLoader.Load(
            new[] { "--config", path },
            defaultPath: Path.Combine(_directory, "unused.json"));

        Assert.True(result.UsedExplicitPath);
        Assert.False(result.WasCreated);
        Assert.Equal(Path.GetFullPath(path), result.Path);
        Assert.Empty(result.Warnings);

        Assert.Equal("base", result.Config.Recognition.Model);
        Assert.False(result.Config.Recognition.UsePersistentWorker);
        Assert.Equal(120, result.Config.Recognition.StartupTimeoutSeconds);
        Assert.Equal(60, result.Config.Recognition.RequestTimeoutSeconds);
        Assert.Equal("Irina", result.Config.Speech.Voice);
        Assert.Equal(2, result.Config.Speech.Rate);
        Assert.Equal(80, result.Config.Speech.Volume);
        Assert.Equal(30, result.Config.System.ShutdownDelaySeconds);
        Assert.Equal(6, result.Config.System.VolumeStepPercent);
    }

    [Fact]
    public void Load_ConfigEqualsForm_IsSupported()
    {
        string path = WriteConfig("""{ "recognition": { "model": "tiny" } }""");

        ConfigLoadResult result = ConfigLoader.Load(
            new[] { $"--config={path}" },
            defaultPath: Path.Combine(_directory, "unused.json"));

        Assert.True(result.UsedExplicitPath);
        Assert.Equal("tiny", result.Config.Recognition.Model);
    }

    [Fact]
    public void Load_MalformedJson_UsesDefaultsAndWarns()
    {
        string path = WriteConfig("""{ "recognition": """);

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.Contains(
            result.Warnings,
            warning => warning.Contains("Не удалось прочитать", StringComparison.Ordinal));
        Assert.Equal("small", result.Config.Recognition.Model);
        Assert.True(result.Config.Recognition.UsePersistentWorker);
    }

    [Fact]
    public void Load_OutOfRangeValues_AreClampedWithWarnings()
    {
        string path = WriteConfig(
            """
            {
              "recognition": {
                "model": "huge",
                "startupTimeoutSeconds": 1,
                "requestTimeoutSeconds": 9999
              },
              "speech": { "rate": 50, "volume": -10 },
              "system": { "shutdownDelaySeconds": -5, "volumeStepPercent": 999 }
            }
            """);

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.Equal("small", result.Config.Recognition.Model);
        Assert.Equal(30, result.Config.Recognition.StartupTimeoutSeconds);
        Assert.Equal(1800, result.Config.Recognition.RequestTimeoutSeconds);
        Assert.Equal(10, result.Config.Speech.Rate);
        Assert.Equal(0, result.Config.Speech.Volume);
        Assert.Equal(0, result.Config.System.ShutdownDelaySeconds);
        Assert.Equal(100, result.Config.System.VolumeStepPercent);
        Assert.Equal(7, result.Warnings.Count);
    }

    [Fact]
    public void Load_MissingPythonPath_WarnsAndClearsValue()
    {
        string missing = Path.Combine(_directory, "python-missing.exe");
        string path = WriteConfig(
            $$"""
            { "recognition": { "pythonPath": {{JsonSerializer.Serialize(missing)}} } }
            """);

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.Null(result.Config.Recognition.PythonPath);
        Assert.Contains(
            result.Warnings,
            warning => warning.Contains("Python", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_ExistingPythonPath_IsResolvedToFullPath()
    {
        string python = Path.Combine(_directory, "python.exe");
        File.WriteAllText(python, string.Empty);

        string path = WriteConfig(
            $$"""
            { "recognition": { "pythonPath": {{JsonSerializer.Serialize(python)}} } }
            """);

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.Equal(Path.GetFullPath(python), result.Config.Recognition.PythonPath);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Load_ExplicitPathMissing_UsesDefaultsWithoutCreatingFile()
    {
        string path = Path.Combine(_directory, "missing.json");

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.True(result.UsedExplicitPath);
        Assert.False(result.WasCreated);
        Assert.False(File.Exists(path));
        Assert.Single(result.Warnings);
        Assert.Equal("small", result.Config.Recognition.Model);
    }

    [Fact]
    public void Load_ConfigWithoutValue_WarnsAndUsesDefaultPath()
    {
        string defaultPath = Path.Combine(_directory, "default", "config.json");

        ConfigLoadResult result = ConfigLoader.Load(
            new[] { "--config" },
            defaultPath: defaultPath);

        Assert.False(result.UsedExplicitPath);
        Assert.True(result.WasCreated);
        Assert.Contains(
            result.Warnings,
            warning => warning.Contains("--config", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_NullSections_FallBackToDefaults()
    {
        string path = WriteConfig(
            """
            { "recognition": null, "speech": {}, "system": null }
            """);

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.Equal("small", result.Config.Recognition.Model);
        Assert.Equal(100, result.Config.Speech.Volume);
        Assert.Equal(10, result.Config.System.ShutdownDelaySeconds);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Load_WakeWordOverrides_AreNormalized()
    {
        string path = WriteConfig(
            """
            {
              "wakeWord": {
                "enabled": false,
                "modelDirectory": "models",
                "phrases": ["Фенрир", "фенрир", "Хей, Фенрир", " "],
                "commandSilenceMilliseconds": 100,
                "commandMaxSeconds": 999,
                "cooldownSeconds": -1,
                "silenceThresholdPercent": 99
              }
            }
            """);

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.False(result.Config.WakeWord.Enabled);
        Assert.True(Path.IsPathRooted(result.Config.WakeWord.ModelDirectory));
        Assert.Equal(
            new[] { "фенрир", "хей фенрир" },
            result.Config.WakeWord.Phrases);
        Assert.Equal(300, result.Config.WakeWord.CommandSilenceMilliseconds);
        Assert.Equal(60, result.Config.WakeWord.CommandMaxSeconds);
        Assert.Equal(0, result.Config.WakeWord.CooldownSeconds);
        Assert.Equal(50, result.Config.WakeWord.SilenceThresholdPercent);
        Assert.Equal(4, result.Warnings.Count);
    }

    [Fact]
    public void Load_MissingDefaultFile_IncludesWakeWordSection()
    {
        string path = Path.Combine(_directory, "wake", "config.json");

        ConfigLoader.Load(Array.Empty<string>(), defaultPath: path);

        string json = File.ReadAllText(path);
        Assert.Contains("\"wakeWord\"", json);
        Assert.Contains("\"фенрир\"", json);
        Assert.Contains("\"commandSilenceMilliseconds\": 1200", json);
    }

    [Fact]
    public void Serialize_RoundTripsThroughLoader()
    {
        var config = new FenrirConfig
        {
            Speech = new SpeechConfig { Rate = 3, Volume = 55 },
            System = new SystemControlConfig { ShutdownDelaySeconds = 45 }
        };

        string path = WriteConfig(ConfigLoader.Serialize(config));

        ConfigLoadResult result = ConfigLoader.Load(new[] { "--config", path });

        Assert.Equal(3, result.Config.Speech.Rate);
        Assert.Equal(55, result.Config.Speech.Volume);
        Assert.Equal(45, result.Config.System.ShutdownDelaySeconds);
    }

    private string WriteConfig(string json)
    {
        string path = Path.Combine(_directory, $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
