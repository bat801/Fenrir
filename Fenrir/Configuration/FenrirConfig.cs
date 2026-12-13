namespace Fenrir.Core.Configuration;

/// <summary>
/// Пользовательские настройки Fenrir. Хранятся в JSON и заменяют
/// переменные окружения, которые раньше приходилось задавать вручную.
/// </summary>
public sealed class FenrirConfig
{
    public RecognitionConfig Recognition { get; set; } = new();

    public SpeechConfig Speech { get; set; } = new();

    public SystemControlConfig System { get; set; } = new();
}

/// <summary>Настройки распознавания речи (Python + faster-whisper).</summary>
public sealed class RecognitionConfig
{
    /// <summary>
    /// Полный путь к python.exe. Если не задан или файл не найден,
    /// Fenrir ищет локальное окружение и Python в PATH.
    /// </summary>
    public string? PythonPath { get; set; }

    /// <summary>Размер модели Whisper: tiny, base, small, medium, large-v3 и т.п.</summary>
    public string Model { get; set; } = "small";

    /// <summary>
    /// Каталог кэша моделей (HF_HOME). По умолчанию
    /// %LOCALAPPDATA%\Fenrir\cache.
    /// </summary>
    public string? CacheDirectory { get; set; }

    /// <summary>
    /// Держать Python-воркер с загруженной моделью между командами.
    /// Если false, каждая команда запускает отдельный процесс.
    /// </summary>
    public bool UsePersistentWorker { get; set; } = true;

    /// <summary>Сколько секунд ждать загрузки модели при старте воркера.</summary>
    public int StartupTimeoutSeconds { get; set; } = 300;

    /// <summary>Сколько секунд ждать распознавания одной фразы.</summary>
    public int RequestTimeoutSeconds { get; set; } = 120;
}

/// <summary>Настройки синтеза речи.</summary>
public sealed class SpeechConfig
{
    /// <summary>Имя установленного голоса. Пусто — выбрать русский автоматически.</summary>
    public string? Voice { get; set; }

    /// <summary>Скорость речи от -10 (медленно) до 10 (быстро).</summary>
    public int Rate { get; set; }

    /// <summary>Громкость речи от 0 до 100.</summary>
    public int Volume { get; set; } = 100;
}

/// <summary>Настройки системных команд.</summary>
public sealed class SystemControlConfig
{
    /// <summary>Задержка выключения и перезагрузки в секундах (0–600).</summary>
    public int ShutdownDelaySeconds { get; set; } = 10;

    /// <summary>Шаг изменения громкости в процентах (2–100).</summary>
    public int VolumeStepPercent { get; set; } = 10;
}
