using System.Text.RegularExpressions;
using Fenrir.Core.Configuration;

namespace Fenrir.Core.Services;

public class SpeechService : ISpeechService
{
    private readonly ISpeechSynthesizer _synth;
    private readonly SpeechConfig _config;
    private readonly TextWriter _output;

    public SpeechService(SpeechConfig? config = null)
        : this(config, new WindowsSpeechSynthesizer())
    {
    }

    internal SpeechService(
        SpeechConfig? config,
        ISpeechSynthesizer synthesizer,
        TextWriter? output = null)
    {
        _config = config ?? new SpeechConfig();
        _synth = synthesizer;
        _output = output ?? Console.Out;

        _synth.SetOutputToDefaultAudioDevice();

        ConfigureVoice();

        _synth.Rate = Math.Clamp(_config.Rate, -10, 10);
        _synth.Volume = Math.Clamp(_config.Volume, 0, 100);
    }

    /// <summary>
    /// Проговаривает текст вслух.
    /// </summary>
    public void Speak(string text)
    {
        string? cleanText = PrepareText(text);
        if (cleanText is null)
            return;

        _output.WriteLine($"🔊 Fenrir: {cleanText}");
        _synth.SpeakAsyncCancelAll(); // Остановить предыдущую речь
        _synth.SpeakAsync(cleanText); // Начать новую
    }

    /// <summary>
    /// Проговаривает и ждёт окончания (для важных сообщений).
    /// </summary>
    public void SpeakSync(string text)
    {
        string? cleanText = PrepareText(text);
        if (cleanText is null)
            return;

        _output.WriteLine($"🔊 Fenrir: {cleanText}");
        _synth.SpeakAsyncCancelAll();
        _synth.Speak(cleanText);
    }

    /// <summary>
    /// Выводит список доступных голосов (для отладки).
    /// </summary>
    public void ListVoices()
    {
        _output.WriteLine("Доступные голоса:");

        foreach (SpeechVoiceInfo voice in _synth.GetInstalledVoices())
        {
            _output.WriteLine(
                $"  - {voice.Name} ({voice.CultureName}, {voice.Gender}, {voice.Age})");
        }
    }

    private static string? PrepareText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        // Убираем эмодзи, они не проговариваются
        string cleanText = Regex.Replace(text, @"[\p{So}\p{Cs}]", "");

        return string.IsNullOrWhiteSpace(cleanText) ? null : cleanText;
    }

    private void ConfigureVoice()
    {
        if (!string.IsNullOrWhiteSpace(_config.Voice))
        {
            SpeechVoiceInfo? configured = _synth.GetInstalledVoices()
                .FirstOrDefault(voice => voice.Name.Equals(
                    _config.Voice,
                    StringComparison.OrdinalIgnoreCase));

            if (configured is not null)
            {
                _synth.SelectVoice(configured.Name);
                _output.WriteLine($"🎤 Выбран голос: {configured.Name}");
                return;
            }

            _output.WriteLine(
                $"⚠️ Голос «{_config.Voice}» не найден. Ищу русский голос.");
        }

        // Ищем русский голос
        SpeechVoiceInfo? russianVoice = _synth.GetInstalledVoices()
            .FirstOrDefault(voice => voice.CultureName.StartsWith(
                "ru",
                StringComparison.OrdinalIgnoreCase));

        if (russianVoice is not null)
        {
            _synth.SelectVoice(russianVoice.Name);
            _output.WriteLine($"🎤 Выбран голос: {russianVoice.Name}");
        }
        else
        {
            _output.WriteLine("⚠️ Русский голос не найден. Используется голос по умолчанию.");
            _output.WriteLine("   Установите русский языковой пакет TTS в Windows.");
        }
    }
}
