namespace Fenrir.Core.Services;

/// <summary>
/// Озвучивание ответов. Отдельный интерфейс позволяет подменять TTS в тестах.
/// </summary>
public interface ISpeechService
{
    void Speak(string text);

    void SpeakSync(string text);

    void ListVoices();
}
