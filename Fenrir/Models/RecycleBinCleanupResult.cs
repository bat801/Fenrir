namespace Fenrir.Core.Models;

/// <summary>
/// Результат очистки корзины. <see cref="Items"/> и <see cref="Bytes"/>
/// заполняются только если оболочка смогла вернуть статистику.
/// </summary>
public sealed class RecycleBinCleanupResult
{
    public bool Cleared { get; init; }
    public string? Error { get; init; }
    public long Items { get; init; }
    public long Bytes { get; init; }
}
