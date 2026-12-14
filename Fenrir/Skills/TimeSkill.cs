using System.Globalization;
using Fenrir.Core.Models;
using Fenrir.Core.Routing;

namespace Fenrir.Core.Skills;

public class TimeSkill : ISkill
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    private readonly TimeProvider _time;

    public TimeSkill(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
    }

    public string Name => "time";

    public string Description => "Время и дата";

    public IReadOnlyList<SkillTrigger> Triggers { get; } = new[]
    {
        new SkillTrigger("который час", priority: 20),
        new SkillTrigger("сколько врем*", priority: 20),
        new SkillTrigger("какое врем*", priority: 20),
        new SkillTrigger("текущ* врем*", priority: 20),
        new SkillTrigger("какое сегодня числ*", priority: 20),
        new SkillTrigger("какая сегодня дат*", priority: 20),
        new SkillTrigger("какой сегодня день", priority: 20),
        new SkillTrigger("текущ* дат*", priority: 20),
        new SkillTrigger("сегодняшн* дат*", priority: 20),
        new SkillTrigger("день недел*", priority: 20)
    };

    public Task<CommandResult> ExecuteAsync(string command)
    {
        DateTime now = _time.GetLocalNow().DateTime;
        var tokens = TextNormalizer.Tokenize(command);

        if (TokenMatcher.ContainsAny(
                tokens,
                "числ*", "дат*",
                "день", "дня", "дню", "днем", "дне",
                "недел*"))
        {
            string dateStr = FormatLongDate(now);
            return Task.FromResult(CommandResult.Ok($"Сегодня {dateStr}"));
        }

        if (TokenMatcher.ContainsAny(tokens, "врем*", "час", "часа", "часов"))
        {
            string timeStr = now.ToString("HH:mm");
            return Task.FromResult(CommandResult.Ok($"Сейчас {timeStr}"));
        }

        // По умолчанию показываем и дату, и время.
        return Task.FromResult(CommandResult.Ok(
            $"{now:HH:mm}, {FormatLongDate(now)}"));
    }

    /// <summary>
    /// Формат «понедельник, 14 декабря 2026 г.» с обычными пробелами:
    /// CLDR в разных версиях ставит перед «г.» неразрывный пробел.
    /// </summary>
    private static string FormatLongDate(DateTime value)
        => $"{value.ToString("dddd, d MMMM yyyy", Russian)} г.";
}
