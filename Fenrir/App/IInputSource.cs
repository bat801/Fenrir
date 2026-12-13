namespace Fenrir.Core.App;

/// <summary>
/// Источник пользовательского ввода: клавиатура, голос или тестовая очередь.
/// </summary>
public interface IInputSource
{
    Task<string> ReadAsync(CancellationToken cancellationToken = default);
}
