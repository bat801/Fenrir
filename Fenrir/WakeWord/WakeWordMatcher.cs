using System.Text.Json;
using Fenrir.Core.Routing;

namespace Fenrir.Core.WakeWord;

/// <summary>
/// Проверяет, прозвучала ли фраза активации в распознанном тексте Vosk.
/// Вынесено отдельно, чтобы покрывать логику тестами без микрофона.
/// </summary>
public static class WakeWordMatcher
{
    public static bool ContainsWakeWord(
        string? text,
        IReadOnlyList<string> phrases)
    {
        IReadOnlyList<string> tokens = TextNormalizer.Tokenize(text);

        if (tokens.Count == 0)
            return false;

        foreach (string phrase in phrases)
        {
            IReadOnlyList<string> pattern = TextNormalizer.Tokenize(phrase);

            if (pattern.Count > 0 && TokenMatcher.Contains(tokens, pattern.ToArray()))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Достаёт текст из JSON-ответа Vosk: final использует <c>text</c>,
    /// partial — <c>partial</c>. Если JSON неожиданный, возвращает вход как есть.
    /// </summary>
    public static string ExtractText(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return string.Empty;

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            if (root.TryGetProperty("text", out JsonElement text))
                return text.GetString() ?? string.Empty;

            if (root.TryGetProperty("partial", out JsonElement partial))
                return partial.GetString() ?? string.Empty;
        }
        catch (JsonException)
        {
        }

        return json;
    }
}
