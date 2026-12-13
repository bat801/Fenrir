using Fenrir.Core.Services;

namespace Fenrir.Tests;

public sealed class WhisperWorkerProtocolTests
{
    [Fact]
    public void Parse_ReadyMessage_ReadsModel()
    {
        WhisperWorkerMessage? message =
            WhisperWorkerProtocol.Parse("{\"ready\":true,\"model\":\"small\"}");

        Assert.NotNull(message);
        Assert.True(message!.Ready);
        Assert.Equal("small", message.Model);
    }

    [Fact]
    public void Parse_TextMessage_ReadsText()
    {
        WhisperWorkerMessage? message =
            WhisperWorkerProtocol.Parse("{\"ok\":true,\"text\":\"привет\"}");

        Assert.NotNull(message);
        Assert.True(message!.Ok);
        Assert.Equal("привет", message.Text);
    }

    [Fact]
    public void Parse_ErrorMessage_ReadsError()
    {
        WhisperWorkerMessage? message =
            WhisperWorkerProtocol.Parse("{\"ok\":false,\"error\":\"boom\"}");

        Assert.NotNull(message);
        Assert.False(message!.Ok);
        Assert.Equal("boom", message.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{\"ok\":")]
    public void Parse_InvalidInput_ReturnsNull(string input)
    {
        Assert.Null(WhisperWorkerProtocol.Parse(input));
    }
}
