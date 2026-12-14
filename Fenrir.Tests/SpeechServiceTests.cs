using Fenrir.Core.Configuration;
using Fenrir.Core.Services;

namespace Fenrir.Tests;

public sealed class SpeechServiceTests
{
    [Theory]
    [InlineData(-50, -1, -10, 0)]
    [InlineData(50, 150, 10, 100)]
    [InlineData(3, 40, 3, 40)]
    public void Constructor_ConfiguresOutputAndClampsSettings(
        int rate,
        int volume,
        int expectedRate,
        int expectedVolume)
    {
        var config = new SpeechConfig { Rate = rate, Volume = volume };
        (SpeechService service, FakeSynthesizer synth, _) = Create(config: config);

        Assert.NotNull(service);
        Assert.True(synth.OutputConfigured);
        Assert.Equal(expectedRate, synth.Rate);
        Assert.Equal(expectedVolume, synth.Volume);
    }

    [Fact]
    public void Constructor_SelectsConfiguredVoiceIgnoringCase()
    {
        var config = new SpeechConfig { Voice = "david" };
        (_, FakeSynthesizer synth, StringWriter output) = Create(
            config,
            Voice("Irina", "ru-RU", "Female"),
            Voice("David", "en-US", "Male"));

        Assert.Equal("David", synth.SelectedVoice);
        Assert.Contains("🎤 Выбран голос: David", output.ToString());
    }

    [Fact]
    public void Constructor_ConfiguredVoiceMissing_FallsBackToRussian()
    {
        var config = new SpeechConfig { Voice = "Missing" };
        (_, FakeSynthesizer synth, StringWriter output) = Create(
            config,
            Voice("David", "en-US", "Male"),
            Voice("Irina", "ru-RU", "Female"));

        Assert.Equal("Irina", synth.SelectedVoice);
        Assert.Contains("Голос «Missing» не найден", output.ToString());
    }

    [Fact]
    public void Constructor_WithoutConfiguredVoice_SelectsRussian()
    {
        (_, FakeSynthesizer synth, StringWriter output) = Create(
            config: null,
            Voice("David", "en-US", "Male"),
            Voice("Irina", "ru-RU", "Female"));

        Assert.Equal("Irina", synth.SelectedVoice);
        Assert.Contains("🎤 Выбран голос: Irina", output.ToString());
    }

    [Fact]
    public void Constructor_WithoutRussianVoice_KeepsDefault()
    {
        (_, FakeSynthesizer synth, StringWriter output) = Create(
            config: null,
            Voice("David", "en-US", "Male"));

        Assert.Null(synth.SelectedVoice);
        Assert.Contains("Русский голос не найден", output.ToString());
    }

    [Fact]
    public void Speak_RemovesEmojiAndCancelsPreviousSpeech()
    {
        (SpeechService service, FakeSynthesizer synth, StringWriter output) = Create();

        service.Speak("Привет 😀мир");

        Assert.Equal(new[] { "Привет мир" }, synth.SpokenAsync);
        Assert.Empty(synth.SpokenSync);
        Assert.Equal(1, synth.CancelCount);
        Assert.Contains("🔊 Fenrir: Привет мир", output.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("😀🔥")]
    public void Speak_BlankOrEmojiOnly_DoesNothing(string text)
    {
        (SpeechService service, FakeSynthesizer synth, _) = Create();

        service.Speak(text);

        Assert.Empty(synth.SpokenAsync);
        Assert.Empty(synth.SpokenSync);
        Assert.Equal(0, synth.CancelCount);
    }

    [Fact]
    public void SpeakSync_RemovesEmojiAndWaitsForCompletion()
    {
        (SpeechService service, FakeSynthesizer synth, StringWriter output) = Create();

        service.SpeakSync("Готово✅");

        Assert.Equal(new[] { "Готово" }, synth.SpokenSync);
        Assert.Empty(synth.SpokenAsync);
        Assert.Equal(1, synth.CancelCount);
        Assert.Contains("🔊 Fenrir: Готово", output.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("😀🔥")]
    public void SpeakSync_BlankOrEmojiOnly_DoesNothing(string text)
    {
        (SpeechService service, FakeSynthesizer synth, _) = Create();

        service.SpeakSync(text);

        Assert.Empty(synth.SpokenAsync);
        Assert.Empty(synth.SpokenSync);
        Assert.Equal(0, synth.CancelCount);
    }

    [Fact]
    public void ListVoices_PrintsVoiceDetails()
    {
        (SpeechService service, _, StringWriter output) = Create(
            config: null,
            Voice("Irina", "ru-RU", "Female"),
            Voice("David", "en-US", "Male"));

        service.ListVoices();

        string text = output.ToString();
        Assert.Contains("Доступные голоса:", text);
        Assert.Contains("  - Irina (ru-RU, Female, Adult)", text);
        Assert.Contains("  - David (en-US, Male, Adult)", text);
    }

    private static (SpeechService Service, FakeSynthesizer Synth, StringWriter Output)
        Create(SpeechConfig? config = null, params SpeechVoiceInfo[] voices)
    {
        var synth = new FakeSynthesizer();
        synth.Voices.AddRange(voices);
        var output = new StringWriter();
        var service = new SpeechService(config, synth, output);
        return (service, synth, output);
    }

    private static SpeechVoiceInfo Voice(
        string name,
        string culture,
        string gender)
        => new(name, culture, gender, "Adult");

    private sealed class FakeSynthesizer : ISpeechSynthesizer
    {
        public List<SpeechVoiceInfo> Voices { get; } = new();

        public int Rate { get; set; }

        public int Volume { get; set; }

        public string? SelectedVoice { get; private set; }

        public bool OutputConfigured { get; private set; }

        public int CancelCount { get; private set; }

        public List<string> SpokenAsync { get; } = new();

        public List<string> SpokenSync { get; } = new();

        public void SetOutputToDefaultAudioDevice() => OutputConfigured = true;

        public IReadOnlyList<SpeechVoiceInfo> GetInstalledVoices() => Voices;

        public void SelectVoice(string name) => SelectedVoice = name;

        public void Speak(string text) => SpokenSync.Add(text);

        public void SpeakAsync(string text) => SpokenAsync.Add(text);

        public void SpeakAsyncCancelAll() => CancelCount++;
    }
}
