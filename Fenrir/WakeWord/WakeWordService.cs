using System.Text.Encodings.Web;
using System.Text.Json;
using Fenrir.Core.Configuration;
using Fenrir.Core.Routing;
using NAudio.Wave;

namespace Fenrir.Core.WakeWord;

/// <summary>
/// Постоянно слушает микрофон, ждёт фразу активации Vosk, затем записывает
/// команду до паузы и передаёт WAV в распознавание Whisper.
/// </summary>
public sealed class WakeWordService : IDisposable
{
    private const int SampleRate = 16000;
    private const int BitsPerSample = 16;
    private const int Channels = 1;

    private static readonly JsonSerializerOptions GrammarJson = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly WakeWordConfig _config;
    private readonly Func<string, CancellationToken, Task<string>> _transcribe;
    private readonly object _lock = new();
    private readonly string _modelDirectory;

    private VoskModel? _model;
    private VoskGrammarRecognizer? _recognizer;
    private WaveInEvent? _waveIn;
    private WaveFileWriter? _writer;

    private TaskCompletionSource<bool>? _wakeSignal;
    private TaskCompletionSource<string?>? _captureCompletion;
    private string? _capturePath;

    private CaptureMode _mode = CaptureMode.Idle;
    private DateTime _captureStartedAt;
    private DateTime _lastSoundAt;
    private DateTime _lastTriggerAt = DateTime.MinValue;
    private bool _heardSpeech;
    private bool _pendingWake;
    private bool _disposed;

    public WakeWordService(
        WakeWordConfig config,
        Func<string, CancellationToken, Task<string>> transcribe)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _transcribe = transcribe ?? throw new ArgumentNullException(nameof(transcribe));

        _modelDirectory = ResolveModelDirectory(config.ModelDirectory);
    }

    public static string DefaultModelDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Fenrir",
        "models",
        "vosk-model-small-ru-0.22");

    private const string ModelFolderName = "vosk-model-small-ru-0.22";

    /// <summary>
    /// Ищет модель в конфиге, рядом с exe (release-пакет) и в профиле пользователя.
    /// </summary>
    public static string ResolveModelDirectory(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "models", ModelFolderName),
            DefaultModelDirectory,
            Path.Combine(Environment.CurrentDirectory, "models", ModelFolderName)
        };

        return candidates.FirstOrDefault(Directory.Exists) ?? DefaultModelDirectory;
    }

    public bool IsAvailable { get; private set; }

    public string? UnavailableReason { get; private set; }

    public bool TryStart()
    {
        if (_disposed)
            return false;

        if (!_config.Enabled)
        {
            UnavailableReason = "wake word отключён в config.json";
            return false;
        }

        if (!Directory.Exists(_modelDirectory))
        {
            UnavailableReason = $"модель Vosk не найдена: {_modelDirectory}";
            return false;
        }

        try
        {
            _model = new VoskModel(_modelDirectory);
            _recognizer = CreateRecognizer(_model);

            _waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(SampleRate, BitsPerSample, Channels),
                BufferMilliseconds = 100,
                NumberOfBuffers = 3
            };

            _waveIn.DataAvailable += OnDataAvailable;
            _waveIn.RecordingStopped += OnRecordingStopped;
            _waveIn.StartRecording();

            IsAvailable = true;
            return true;
        }
        catch (Exception ex)
        {
            UnavailableReason = ex.Message;
            DisposeAudio();
            return false;
        }
    }

    /// <summary>Ручной запуск прослушивания из меню трея.</summary>
    public void TriggerListen()
    {
        if (!IsAvailable || _disposed)
            return;

        lock (_lock)
        {
            if (_mode != CaptureMode.Idle)
                return;

            if (_wakeSignal is not null)
                StartCaptureLocked();
            else
                _pendingWake = true;
        }
    }

    /// <summary>
    /// Ждёт фразу активации, записывает команду и возвращает распознанный текст.
    /// </summary>
    public async Task<string> WaitForCommandAsync(
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable || _disposed)
            return string.Empty;

        cancellationToken.ThrowIfCancellationRequested();

        TaskCompletionSource<bool>? wakeSignal = null;
        Task<string?>? captureTask = null;

        lock (_lock)
        {
            if (_mode == CaptureMode.Idle && _pendingWake)
            {
                _pendingWake = false;
                StartCaptureLocked();
            }

            if (_mode == CaptureMode.Idle)
            {
                wakeSignal = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _wakeSignal = wakeSignal;
            }
            else if (_mode == CaptureMode.Capturing)
            {
                captureTask = _captureCompletion?.Task;
            }
        }

        if (wakeSignal is not null)
        {
            using var wakeRegistration = cancellationToken.Register(
                () => wakeSignal.TrySetCanceled(cancellationToken));

            try
            {
                await wakeSignal.Task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                lock (_lock)
                {
                    if (ReferenceEquals(_wakeSignal, wakeSignal))
                        _wakeSignal = null;
                }

                throw;
            }

            lock (_lock)
                captureTask = _captureCompletion?.Task;
        }

        if (captureTask is null)
            return string.Empty;

        using var captureRegistration = cancellationToken.Register(AbortCapture);

        string? path = await captureTask.ConfigureAwait(false);

        if (path is null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return string.Empty;
        }

        try
        {
            return await _transcribe(path, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(path);
            ResetToIdle();
        }
    }

    private VoskGrammarRecognizer CreateRecognizer(VoskModel model)
    {
        string[] phrases = _config.Phrases.Length == 0
            ? new[] { "фенрир" }
            : _config.Phrases;

        string grammar =
            "[" +
            string.Join(
                ", ",
                phrases
                    .Select(TextNormalizer.Normalize)
                    .Where(phrase => phrase.Length > 0)
                    .Select(phrase => JsonSerializer.Serialize(phrase, GrammarJson))) +
            ", \"[unk]\"]";

        return new VoskGrammarRecognizer(model, SampleRate, grammar);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            if (_mode == CaptureMode.Capturing)
            {
                _writer?.Write(e.Buffer, 0, e.BytesRecorded);

                DateTime now = DateTime.UtcNow;

                if (HasSound(e.Buffer, e.BytesRecorded))
                {
                    _lastSoundAt = now;
                    _heardSpeech = true;
                }

                if (ShouldFinishCapture(now))
                    FinishCaptureLocked();

                return;
            }

            if (_mode != CaptureMode.Idle || _recognizer is null)
                return;

            bool final = _recognizer.AcceptWaveform(e.Buffer, e.BytesRecorded);
            string json = final ? _recognizer.Result() : _recognizer.PartialResult();
            string text = WakeWordMatcher.ExtractText(json);

            if (!WakeWordMatcher.ContainsWakeWord(text, _config.Phrases))
                return;

            // Команда принимается только когда цикл действительно ждёт ввод;
            // иначе запись осталась бы без получателя.
            if (_wakeSignal is null)
                return;

            DateTime triggerTime = DateTime.UtcNow;

            if ((triggerTime - _lastTriggerAt).TotalSeconds < _config.CooldownSeconds)
                return;

            _lastTriggerAt = triggerTime;
            _recognizer.Reset();
            StartCaptureLocked();
        }
    }

    private bool HasSound(byte[] buffer, int bytesRecorded)
    {
        int sampleCount = bytesRecorded / sizeof(short);

        if (sampleCount == 0)
            return false;

        double sum = 0;

        for (int i = 0; i < sampleCount; i++)
        {
            short sample = BitConverter.ToInt16(buffer, i * sizeof(short));
            double value = sample / 32768.0;
            sum += value * value;
        }

        double rms = Math.Sqrt(sum / sampleCount);
        return rms >= _config.SilenceThresholdPercent / 100.0;
    }

    private bool ShouldFinishCapture(DateTime now)
    {
        double totalSeconds = (now - _captureStartedAt).TotalSeconds;

        if (totalSeconds >= _config.CommandMaxSeconds)
            return true;

        if (!_heardSpeech || totalSeconds < 0.35)
            return false;

        return (now - _lastSoundAt).TotalMilliseconds >=
               _config.CommandSilenceMilliseconds;
    }

    private void StartCaptureLocked()
    {
        _mode = CaptureMode.Capturing;
        _capturePath = Path.Combine(
            Path.GetTempPath(),
            $"fenrir_wake_{Guid.NewGuid():N}.wav");
        _writer = new WaveFileWriter(
            _capturePath,
            new WaveFormat(SampleRate, BitsPerSample, Channels));

        _captureStartedAt = DateTime.UtcNow;
        _lastSoundAt = _captureStartedAt;
        _heardSpeech = false;
        _captureCompletion = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        TaskCompletionSource<bool>? wakeSignal = _wakeSignal;
        _wakeSignal = null;
        wakeSignal?.TrySetResult(true);

        _ = Task.Run(() =>
        {
            try
            {
                Console.Beep(880, 80);
            }
            catch
            {
            }
        });
    }

    private void FinishCaptureLocked()
    {
        if (_mode != CaptureMode.Capturing)
            return;

        _mode = CaptureMode.Transcribing;

        try
        {
            _writer?.Dispose();
        }
        catch
        {
        }

        _writer = null;

        string? path = _capturePath;
        _capturePath = null;

        TaskCompletionSource<string?>? completion = _captureCompletion;
        _captureCompletion = null;
        completion?.TrySetResult(path);
    }

    private void AbortCapture()
    {
        lock (_lock)
        {
            if (_mode != CaptureMode.Capturing)
                return;

            string? path = _capturePath;
            _capturePath = null;

            try
            {
                _writer?.Dispose();
            }
            catch
            {
            }

            _writer = null;
            _mode = CaptureMode.Idle;
            _recognizer?.Reset();

            TaskCompletionSource<string?>? completion = _captureCompletion;
            _captureCompletion = null;

            TryDelete(path);
            completion?.TrySetResult(null);
        }
    }

    private void ResetToIdle()
    {
        lock (_lock)
        {
            if (_mode == CaptureMode.Capturing)
                return;

            _mode = CaptureMode.Idle;
            _recognizer?.Reset();
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            Console.WriteLine(
                $"⚠️ Wake word: запись остановлена: {e.Exception.Message}");
        }
    }

    private static void TryDelete(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
        }
    }

    private void DisposeAudio()
    {
        if (_waveIn is not null)
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            _waveIn.RecordingStopped -= OnRecordingStopped;

            try
            {
                _waveIn.StopRecording();
            }
            catch
            {
            }

            _waveIn.Dispose();
            _waveIn = null;
        }

        _recognizer?.Dispose();
        _recognizer = null;

        _model?.Dispose();
        _model = null;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            IsAvailable = false;
            _mode = CaptureMode.Idle;

            try
            {
                _writer?.Dispose();
            }
            catch
            {
            }

            _writer = null;
            TryDelete(_capturePath);
            _capturePath = null;

            _wakeSignal?.TrySetCanceled();
            _wakeSignal = null;

            _captureCompletion?.TrySetResult(null);
            _captureCompletion = null;
        }

        DisposeAudio();
    }

    private enum CaptureMode
    {
        Idle,
        Capturing,
        Transcribing
    }
}
