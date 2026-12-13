using Fenrir.Core.WakeWord;

namespace Fenrir.Tests;

public sealed class WakeWordMatcherTests
{
    private static readonly string[] Phrases =
    {
        "фенрир",
        "фенрир проснись",
        "хей фенрир"
    };

    [Theory]
    [InlineData("фенрир", true)]
    [InlineData("Фенрир!", true)]
    [InlineData("хей фенрир", true)]
    [InlineData("фенрир проснись", true)]
    [InlineData("ну фенрир давай", true)]
    [InlineData("фенир", false)]
    [InlineData("включи свет", false)]
    [InlineData("", false)]
    public void ContainsWakeWord_RecognizesPhrases(string text, bool expected)
    {
        Assert.Equal(expected, WakeWordMatcher.ContainsWakeWord(text, Phrases));
    }

    [Fact]
    public void ContainsWakeWord_EmptyPhraseList_ReturnsFalse()
    {
        Assert.False(WakeWordMatcher.ContainsWakeWord("фенрир", Array.Empty<string>()));
    }

    [Theory]
    [InlineData("""{"text":"фенрир"}""", "фенрир")]
    [InlineData("""{"partial":"хей фен"}""", "хей фен")]
    [InlineData("""{"text":""}""", "")]
    public void ExtractText_ReadsVoskFields(string json, string expected)
    {
        Assert.Equal(expected, WakeWordMatcher.ExtractText(json));
    }

    [Theory]
    [InlineData("not json")]
    public void ExtractText_InvalidJson_ReturnsInput(string json)
    {
        Assert.Equal(json, WakeWordMatcher.ExtractText(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ExtractText_EmptyInput_ReturnsEmpty(string json)
    {
        Assert.Equal(string.Empty, WakeWordMatcher.ExtractText(json));
    }
}
