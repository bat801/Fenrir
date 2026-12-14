namespace Fenrir.Core.Services;

/// <summary>
/// Открывает URL в браузере по умолчанию. Отдельный интерфейс позволяет
/// подменять запуск процесса в тестах.
/// </summary>
public interface IUrlLauncher
{
    /// <summary>
    /// Открывает URL. Бросает исключение, если запуск не удался.
    /// </summary>
    void Open(string url);
}
