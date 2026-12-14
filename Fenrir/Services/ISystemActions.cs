namespace Fenrir.Core.Services;

/// <summary>Мультимедийные клавиши громкости.</summary>
public enum VolumeKey
{
    Up,
    Down,
    Mute
}

/// <summary>
/// Побочные системные действия для SystemSkill. Отдельный интерфейс
/// позволяет тестировать навык без реального выключения компьютера.
/// </summary>
public interface ISystemActions
{
    void Shutdown(int delaySeconds);

    void Restart(int delaySeconds);

    void CancelShutdown();

    void Hibernate();

    void OpenTaskManager();

    /// <summary>
    /// Блокирует рабочую станцию. Возвращает <c>false</c>, если ОС отказала.
    /// </summary>
    bool LockWorkstation();

    /// <summary>Нажимает мультимедийную клавишу указанное число раз.</summary>
    void PressVolumeKey(VolumeKey key, int presses);
}
