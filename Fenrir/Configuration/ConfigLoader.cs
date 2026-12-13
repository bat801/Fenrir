using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Fenrir.Core.Routing;

namespace Fenrir.Core.Configuration;

/// <summary>Результат загрузки конфигурации вместе с предупреждениями.</summary>
public sealed class ConfigLoadResult
{
    public FenrirConfig Config { get; init; } = new();

    public string Path { get; init; } = string.Empty;

    /// <summary>True, если файл конфигурации был создан со значениями по умолчанию.</summary>
    public bool WasCreated { get; init; }

    /// <summary>True, если путь задан через <c>--config</c>.</summary>
    public bool UsedExplicitPath { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    public bool HasWarnings => Warnings.Count > 0;
}

/// <summary>
/// Читает JSON-конфигурацию Fenrir, создаёт файл при первом запуске,
/// проверяет значения и подсказывает, что было исправлено.
/// </summary>
public static class ConfigLoader
{
    public const string ConfigArgument = "--config";

    private static readonly string[] KnownModels =
    {
        "tiny", "tiny.en",
        "base", "base.en",
        "small", "small.en",
        "medium", "medium.en",
        "large-v1", "large-v2", "large-v3", "large-v3-turbo",
        "distil-small.en", "distil-medium.en",
        "distil-large-v2", "distil-large-v3"
    };

    private static readonly string[] DefaultWakePhrases =
    {
        "фенрир",
        "фенрир проснись",
        "хей фенрир",
        "привет фенрир"
    };

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// %APPDATA%\Fenrir\config.json, либо config.json рядом с exe,
    /// если папка профиля недоступна.
    /// </summary>
    public static string DefaultPath
    {
        get
        {
            string appData = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData);

            if (string.IsNullOrWhiteSpace(appData))
                return System.IO.Path.Combine(AppContext.BaseDirectory, "config.json");

            return System.IO.Path.Combine(appData, "Fenrir", "config.json");
        }
    }

    /// <summary>
    /// Загружает конфигурацию. <paramref name="defaultPath"/> нужен для тестов,
    /// в обычном запуске используется <see cref="DefaultPath"/>.
    /// </summary>
    public static ConfigLoadResult Load(string[] args, string? defaultPath = null)
    {
        var warnings = new List<string>();
        string fallbackPath = defaultPath ?? DefaultPath;

        bool usedExplicitPath = TryResolveExplicitPath(args, warnings, out string explicitPath);
        string path = usedExplicitPath ? explicitPath : fallbackPath;

        FenrirConfig config;
        bool wasCreated = false;

        if (!File.Exists(path))
        {
            config = new FenrirConfig();

            if (usedExplicitPath)
            {
                warnings.Add(
                    $"Файл конфигурации не найден: {path}. " +
                    "Использую настройки по умолчанию.");
            }
            else
            {
                wasCreated = TryWriteDefault(path, warnings);
            }
        }
        else
        {
            config = ReadFile(path, warnings);
        }

        Normalize(config, warnings);

        return new ConfigLoadResult
        {
            Config = config,
            Path = path,
            WasCreated = wasCreated,
            UsedExplicitPath = usedExplicitPath,
            Warnings = warnings
        };
    }

    public static string Serialize(FenrirConfig config)
        => JsonSerializer.Serialize(config, WriteOptions);

    /// <summary>Приводит значения к допустимым границам и заполняет пропуски.</summary>
    public static void Normalize(FenrirConfig config, List<string>? warnings = null)
    {
        config.Recognition ??= new RecognitionConfig();
        config.Speech ??= new SpeechConfig();
        config.System ??= new SystemControlConfig();
        config.WakeWord ??= new WakeWordConfig();

        NormalizeRecognition(config.Recognition, warnings);
        NormalizeSpeech(config.Speech, warnings);
        NormalizeSystem(config.System, warnings);
        NormalizeWakeWord(config.WakeWord, warnings);
    }

    private static void NormalizeRecognition(
        RecognitionConfig config,
        List<string>? warnings)
    {
        string model = (config.Model ?? string.Empty).Trim().ToLowerInvariant();

        if (model.Length == 0)
            model = "small";
        else if (!KnownModels.Contains(model, StringComparer.Ordinal))
        {
            Warn(warnings, $"Неизвестная модель «{model}». Использую small.");
            model = "small";
        }

        config.Model = model;

        config.PythonPath = NormalizeExistingFile(
            config.PythonPath,
            "Python",
            warnings);

        config.CacheDirectory = NormalizeDirectory(config.CacheDirectory, warnings);

        config.StartupTimeoutSeconds = Clamp(
            config.StartupTimeoutSeconds, 30, 3600,
            "recognition.startupTimeoutSeconds", warnings);

        config.RequestTimeoutSeconds = Clamp(
            config.RequestTimeoutSeconds, 10, 1800,
            "recognition.requestTimeoutSeconds", warnings);
    }

    private static void NormalizeSpeech(SpeechConfig config, List<string>? warnings)
    {
        config.Voice = string.IsNullOrWhiteSpace(config.Voice)
            ? null
            : config.Voice!.Trim();

        config.Rate = Clamp(config.Rate, -10, 10, "speech.rate", warnings);
        config.Volume = Clamp(config.Volume, 0, 100, "speech.volume", warnings);
    }

    private static void NormalizeSystem(
        SystemControlConfig config,
        List<string>? warnings)
    {
        config.ShutdownDelaySeconds = Clamp(
            config.ShutdownDelaySeconds, 0, 600,
            "system.shutdownDelaySeconds", warnings);

        config.VolumeStepPercent = Clamp(
            config.VolumeStepPercent, 2, 100,
            "system.volumeStepPercent", warnings);
    }

    private static void NormalizeWakeWord(
        WakeWordConfig config,
        List<string>? warnings)
    {
        config.Phrases = (config.Phrases ?? Array.Empty<string>())
            .Select(TextNormalizer.Normalize)
            .Where(phrase => phrase.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (config.Phrases.Length == 0)
            config.Phrases = DefaultWakePhrases;

        config.ModelDirectory = NormalizeDirectory(config.ModelDirectory, warnings);

        config.CommandSilenceMilliseconds = Clamp(
            config.CommandSilenceMilliseconds, 300, 5000,
            "wakeWord.commandSilenceMilliseconds", warnings);

        config.CommandMaxSeconds = Clamp(
            config.CommandMaxSeconds, 3, 60,
            "wakeWord.commandMaxSeconds", warnings);

        config.CooldownSeconds = Clamp(
            config.CooldownSeconds, 0, 30,
            "wakeWord.cooldownSeconds", warnings);

        config.SilenceThresholdPercent = Clamp(
            config.SilenceThresholdPercent, 1, 50,
            "wakeWord.silenceThresholdPercent", warnings);
    }

    private static string? NormalizeExistingFile(
        string? value,
        string label,
        List<string>? warnings)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string expanded = Environment.ExpandEnvironmentVariables(value.Trim());

        if (!File.Exists(expanded))
        {
            Warn(warnings,
                $"{label} не найден по пути «{expanded}». Будет выполнен автопоиск.");
            return null;
        }

        return System.IO.Path.GetFullPath(expanded);
    }

    private static string? NormalizeDirectory(string? value, List<string>? warnings)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string expanded = Environment.ExpandEnvironmentVariables(value.Trim());

        try
        {
            return System.IO.Path.GetFullPath(expanded);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            Warn(warnings, $"Некорректный путь кэша «{expanded}»: {ex.Message}");
            return null;
        }
    }

    private static int Clamp(
        int value,
        int min,
        int max,
        string name,
        List<string>? warnings)
    {
        if (value < min)
        {
            Warn(warnings, $"{name} = {value} ниже минимума. Использую {min}.");
            return min;
        }

        if (value > max)
        {
            Warn(warnings, $"{name} = {value} выше максимума. Использую {max}.");
            return max;
        }

        return value;
    }

    private static void Warn(List<string>? warnings, string message)
        => warnings?.Add(message);

    private static bool TryResolveExplicitPath(
        string[] args,
        List<string> warnings,
        out string path)
    {
        path = string.Empty;

        for (int i = 0; i < args.Length; i++)
        {
            string argument = args[i];

            if (argument.Equals(ConfigArgument, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length ||
                    args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    warnings.Add("Параметр --config указан без пути.");
                    return false;
                }

                path = ResolvePath(args[i + 1]);
                return true;
            }

            string prefix = ConfigArgument + "=";

            if (argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string value = argument[prefix.Length..];

                if (string.IsNullOrWhiteSpace(value))
                {
                    warnings.Add("Параметр --config указан без пути.");
                    return false;
                }

                path = ResolvePath(value);
                return true;
            }
        }

        return false;
    }

    private static string ResolvePath(string value)
    {
        string expanded = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));

        try
        {
            return System.IO.Path.GetFullPath(expanded);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return expanded;
        }
    }

    private static FenrirConfig ReadFile(string path, List<string> warnings)
    {
        try
        {
            string json = File.ReadAllText(path);

            FenrirConfig? config = JsonSerializer.Deserialize<FenrirConfig>(
                json,
                ReadOptions);

            return config ?? new FenrirConfig();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            warnings.Add(
                $"Не удалось прочитать конфигурацию «{path}»: {ex.Message}. " +
                "Использую настройки по умолчанию.");

            return new FenrirConfig();
        }
    }

    private static bool TryWriteDefault(string path, List<string> warnings)
    {
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(path);

            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            const string header =
                "// Fenrir configuration. Run \"Fenrir.exe --diagnose\" to see the active values.\n" +
                "// Unknown fields are ignored; comments and trailing commas are allowed.\n";

            File.WriteAllText(
                path,
                header + Serialize(new FenrirConfig()),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            return true;
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException)
        {
            warnings.Add(
                $"Не удалось создать конфигурацию «{path}»: {ex.Message}");
            return false;
        }
    }
}
