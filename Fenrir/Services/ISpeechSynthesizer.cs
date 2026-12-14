namespace Fenrir.Core.Services;

/// <summary>
/// Информация об установленном голосе, не зависящая от System.Speech.
/// </summary>
public sealed record SpeechVoiceInfo(
    string Name,
    string CultureName,
    string Gender,
    string Age);

/// <summary>
/// Обёртка над синтезатором речи. Отдельный интерфейс позволяет тестировать
/// <see cref="SpeechService"/> без реального аудиоустройства.
/// </summary>
public interface ISpeechSynthesizer
{
    int Rate { get; set; }

    int Volume { get; set; }

    void SetOutputToDefaultAudioDevice();

    IReadOnlyList<SpeechVoiceInfo> GetInstalledVoices();

    void SelectVoice(string name);

    void Speak(string text);

    void SpeakAsync(string text);

    void SpeakAsyncCancelAll();
}
