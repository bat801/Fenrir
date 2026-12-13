using System.Text.Json;

namespace Fenrir.Core.Services;

internal sealed class WhisperWorkerMessage
{
    public bool Ready { get; set; }

    public bool Ok { get; set; }

    public string? Text { get; set; }

    public string? Error { get; set; }

    public string? Model { get; set; }
}

/// <summary>
/// Разбор строк JSON-протокола Python-воркера.
/// </summary>
internal static class WhisperWorkerProtocol
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static WhisperWorkerMessage? Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        try
        {
            return JsonSerializer.Deserialize<WhisperWorkerMessage>(line, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
