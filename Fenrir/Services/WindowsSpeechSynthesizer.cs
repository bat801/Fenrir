using System.Speech.Synthesis;

namespace Fenrir.Core.Services;

/// <summary>
/// Реализация <see cref="ISpeechSynthesizer"/> поверх System.Speech.
/// </summary>
public sealed class WindowsSpeechSynthesizer : ISpeechSynthesizer
{
    private readonly SpeechSynthesizer _synth = new();

    public int Rate
    {
        get => _synth.Rate;
        set => _synth.Rate = value;
    }

    public int Volume
    {
        get => _synth.Volume;
        set => _synth.Volume = value;
    }

    public void SetOutputToDefaultAudioDevice()
        => _synth.SetOutputToDefaultAudioDevice();

    public IReadOnlyList<SpeechVoiceInfo> GetInstalledVoices()
        => _synth.GetInstalledVoices()
            .Select(voice => new SpeechVoiceInfo(
                voice.VoiceInfo.Name,
                voice.VoiceInfo.Culture.Name,
                voice.VoiceInfo.Gender.ToString(),
                voice.VoiceInfo.Age.ToString()))
            .ToArray();

    public void SelectVoice(string name) => _synth.SelectVoice(name);

    public void Speak(string text) => _synth.Speak(text);

    public void SpeakAsync(string text) => _synth.SpeakAsync(text);

    public void SpeakAsyncCancelAll() => _synth.SpeakAsyncCancelAll();
}
