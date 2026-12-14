using Fenrir.Core.Models;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class TimeSkillTests
{
    [Fact]
    public async Task ExecuteAsync_TimeQuestion_ReturnsTime()
    {
        var skill = new TimeSkill(Fixed(new DateTime(2026, 12, 14, 9, 5, 0)));

        CommandResult result = await skill.ExecuteAsync("который час");

        Assert.True(result.Success);
        Assert.Equal("Сейчас 09:05", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_DateQuestion_ReturnsRussianDate()
    {
        var skill = new TimeSkill(Fixed(new DateTime(2026, 12, 14, 9, 5, 0)));

        CommandResult result = await skill.ExecuteAsync("какое сегодня число");

        Assert.True(result.Success);
        Assert.Equal(
            "Сегодня понедельник, 14 декабря 2026 г.",
            result.Message);
    }

    [Theory]
    [InlineData("какой сегодня день")]
    [InlineData("день недели")]
    public async Task ExecuteAsync_WeekdayQuestion_UsesDateBranch(string command)
    {
        var skill = new TimeSkill(Fixed(new DateTime(2026, 12, 14, 9, 5, 0)));

        CommandResult result = await skill.ExecuteAsync(command);

        Assert.Equal(
            "Сегодня понедельник, 14 декабря 2026 г.",
            result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownQuestion_ReturnsDateAndTime()
    {
        var skill = new TimeSkill(Fixed(new DateTime(2026, 12, 14, 9, 5, 0)));

        CommandResult result = await skill.ExecuteAsync("подскажи");

        Assert.True(result.Success);
        Assert.Equal(
            "09:05, понедельник, 14 декабря 2026 г.",
            result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Midnight_ReturnsZeroHours()
    {
        var skill = new TimeSkill(Fixed(new DateTime(2026, 12, 31, 0, 0, 0)));

        CommandResult result = await skill.ExecuteAsync("сколько времени");

        Assert.Equal("Сейчас 00:00", result.Message);
    }

    private static TimeProvider Fixed(DateTime localTime)
        => new FixedTimeProvider(
            new DateTimeOffset(localTime, TimeSpan.Zero));

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
