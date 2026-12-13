using Fenrir.Core.Services;
using Fenrir.Core.WakeWord;

namespace Fenrir.Core.App;

/// <summary>
/// Читает команду параллельно с клавиатуры и из голосового ввода.
/// Первый источник, который вернул результат, отменяет второй.
/// </summary>
public sealed class ConsoleInputSource : IInputSource
{
    private readonly Func<CancellationToken, Task<string>> _voiceInput;

    public ConsoleInputSource(
        RecognitionService recognition,
        WakeWordService? wakeWord = null)
    {
        ArgumentNullException.ThrowIfNull(recognition);

        _voiceInput = wakeWord is { IsAvailable: true }
            ? wakeWord.WaitForCommandAsync
            : recognition.ListenAsync;
    }

    public async Task<string> ReadAsync(CancellationToken cancellationToken = default)
    {
        // При перенаправленном stdin (скрипты, тесты) клавиатурный опрос недоступен.
        if (Console.IsInputRedirected)
        {
            string? redirected = await Console.In.ReadLineAsync(cancellationToken);
            return Normalize(redirected ?? string.Empty);
        }

        Console.Write("> ");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var keyboardTask = Task.Run(() => ReadKeyboard(cts.Token), cts.Token);
        var voiceTask = _voiceInput(cts.Token);
        Task completedTask = await Task.WhenAny(keyboardTask, voiceTask);

        string input;

        if (completedTask == keyboardTask)
        {
            cts.Cancel();
            input = await keyboardTask;
        }
        else
        {
            input = await voiceTask;
            cts.Cancel();

            await Task.Delay(100, CancellationToken.None);

            while (Console.KeyAvailable)
                Console.ReadKey(true);

            if (!string.IsNullOrWhiteSpace(input))
                Console.WriteLine(input);
        }

        return Normalize(input);
    }

    private static string ReadKeyboard(CancellationToken cancellationToken)
    {
        var line = new System.Text.StringBuilder();

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!Console.KeyAvailable)
            {
                Thread.Sleep(50);
                continue;
            }

            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return line.ToString().Trim();
            }

            if (key.Key == ConsoleKey.Backspace && line.Length > 0)
            {
                line.Length--;
                Console.Write("\b \b");
            }
            else if (!char.IsControl(key.KeyChar))
            {
                line.Append(key.KeyChar);
                Console.Write(key.KeyChar);
            }
        }

        return string.Empty;
    }

    private static string Normalize(string input)
        => input.TrimEnd('.').Trim();
}
