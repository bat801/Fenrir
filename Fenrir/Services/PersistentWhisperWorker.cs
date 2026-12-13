using System.Diagnostics;

namespace Fenrir.Core.Services;

/// <summary>
/// Долгоживущий Python-процесс, который загружает модель Whisper один раз
/// и распознаёт WAV-файлы по одному JSON-сообщению на запрос.
/// </summary>
internal sealed class PersistentWhisperWorker : IAsyncDisposable
{
    private readonly TimeSpan _readyTimeout;
    private readonly TimeSpan _requestTimeout;

    private readonly string _pythonExe;
    private readonly string _workerScriptPath;
    private readonly Action<ProcessStartInfo> _configureEnvironment;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private Process? _process;
    private string? _lastError;
    private bool _disposed;

    public PersistentWhisperWorker(
        string pythonExe,
        string workerScriptPath,
        Action<ProcessStartInfo> configureEnvironment,
        TimeSpan? readyTimeout = null,
        TimeSpan? requestTimeout = null)
    {
        _pythonExe = pythonExe;
        _workerScriptPath = workerScriptPath;
        _configureEnvironment = configureEnvironment;
        _readyTimeout = readyTimeout ?? TimeSpan.FromMinutes(5);
        _requestTimeout = requestTimeout ?? TimeSpan.FromMinutes(2);
    }

    /// <summary>
    /// Возвращает распознанный текст или <c>null</c>, если воркер недоступен —
    /// тогда вызывающая сторона использует одноразовый запуск.
    /// </summary>
    public async Task<string?> TryTranscribeAsync(
        string wavPath,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (_disposed || !File.Exists(_workerScriptPath))
                return null;

            Process? process = await EnsureStartedAsync(cancellationToken);
            if (process is null)
                return null;

            try
            {
                await process.StandardInput.WriteLineAsync(wavPath);
                await process.StandardInput.FlushAsync();
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                await StopAsync();
                return null;
            }

            string? line = await ReadLineAsync(
                process.StandardOutput,
                _requestTimeout,
                cancellationToken);

            if (line is null)
            {
                await StopAsync();
                return null;
            }

            WhisperWorkerMessage? message = WhisperWorkerProtocol.Parse(line);

            if (message is null)
                return null;

            if (!message.Ok)
            {
                if (!string.IsNullOrWhiteSpace(message.Error))
                    _lastError = message.Error;

                return null;
            }

            return message.Text ?? string.Empty;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Process?> EnsureStartedAsync(CancellationToken cancellationToken)
    {
        if (_process is { HasExited: false })
            return _process;

        await StopAsync();

        var psi = new ProcessStartInfo
        {
            FileName = _pythonExe,
            Arguments = $"\"{_workerScriptPath}\"",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            // Encoding.UTF8 добавляет BOM в начало stdin — Python принял бы его
            // за часть первого пути к файлу.
            StandardInputEncoding = new System.Text.UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };

        _configureEnvironment(psi);

        Process? process;

        try
        {
            process = Process.Start(psi);
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            return null;
        }

        if (process is null)
            return null;

        _ = DrainErrorsAsync(process);

        string? readyLine = await ReadLineAsync(
            process.StandardOutput,
            _readyTimeout,
            cancellationToken);

        WhisperWorkerMessage? ready = WhisperWorkerProtocol.Parse(readyLine);

        if (ready is not { Ready: true })
        {
            _lastError = ready?.Error ?? _lastError ?? "Whisper worker не запустился.";
            Kill(process);
            return null;
        }

        _process = process;
        return process;
    }

    private async Task DrainErrorsAsync(Process process)
    {
        try
        {
            string? line;

            while ((line = await process.StandardError.ReadLineAsync()) is not null)
            {
                if (!string.IsNullOrWhiteSpace(line))
                    _lastError = line.Trim();
            }
        }
        catch
        {
            // Процесс завершился — это ожидаемо при остановке воркера.
        }
    }

    private static async Task<string?> ReadLineAsync(
        TextReader reader,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            return await reader.ReadLineAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task StopAsync()
    {
        Process? process = _process;
        _process = null;

        if (process is null)
            return;

        try
        {
            if (!process.HasExited)
            {
                try
                {
                    await process.StandardInput.WriteLineAsync("__exit__");
                    await process.StandardInput.FlushAsync();
                }
                catch
                {
                }

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

                try
                {
                    await process.WaitForExitAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                }
            }
        }
        finally
        {
            Kill(process);
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        await _gate.WaitAsync();

        try
        {
            await StopAsync();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}
