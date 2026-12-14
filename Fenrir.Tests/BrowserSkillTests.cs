using Fenrir.Core.Models;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class BrowserSkillTests
{
    [Theory]
    [InlineData("открой хром", "https://google.com")]
    [InlineData("запусти chrome", "https://google.com")]
    [InlineData("открой браузер", "https://yandex.ru")]
    [InlineData("открой яндекс", "https://yandex.ru")]
    public async Task ExecuteAsync_SelectsUrlByBrowserName(
        string command,
        string expectedUrl)
    {
        var launcher = new RecordingLauncher();
        var skill = new BrowserSkill(launcher);

        CommandResult result = await skill.ExecuteAsync(command);

        Assert.True(result.Success);
        Assert.Equal(expectedUrl, launcher.LastUrl);
        Assert.Contains(expectedUrl, result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_LauncherThrows_ReturnsFailureWithReason()
    {
        var skill = new BrowserSkill(new ThrowingLauncher("нет обработчика"));

        CommandResult result = await skill.ExecuteAsync("открой браузер");

        Assert.False(result.Success);
        Assert.Contains("Не удалось открыть браузер", result.Message);
        Assert.Contains("нет обработчика", result.Message);
    }

    private sealed class RecordingLauncher : IUrlLauncher
    {
        public string? LastUrl { get; private set; }

        public void Open(string url) => LastUrl = url;
    }

    private sealed class ThrowingLauncher : IUrlLauncher
    {
        private readonly string _message;

        public ThrowingLauncher(string message)
        {
            _message = message;
        }

        public void Open(string url)
            => throw new InvalidOperationException(_message);
    }
}
