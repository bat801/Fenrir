using Fenrir.Core.Models;

namespace Fenrir.Core.Services;

/// <summary>
/// Очистка корзины Windows. Отдельный интерфейс позволяет подменять
/// системный вызов в тестах.
/// </summary>
public interface IRecycleBinCleaner
{
    RecycleBinCleanupResult Clean();
}
