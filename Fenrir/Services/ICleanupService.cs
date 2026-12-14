using Fenrir.Core.Models;

namespace Fenrir.Core.Services;

/// <summary>
/// Очистка корзины и временных папок. Отдельный интерфейс позволяет
/// подменять файловые операции в тестах.
/// </summary>
public interface ICleanupService
{
    CleanupReport Clean();
}
