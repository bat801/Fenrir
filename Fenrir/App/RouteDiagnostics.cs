using Fenrir.Core.Routing;
using Fenrir.Core.Skills;

namespace Fenrir.Core.App;

/// <summary>
/// Диагностика маршрутизации: Fenrir.exe --route "текст команды".
/// </summary>
public static class RouteDiagnostics
{
    public static bool TryHandle(
        string[] args,
        IReadOnlyList<ISkill> skills,
        TextWriter output)
    {
        int index = Array.FindIndex(
            args,
            argument => argument.Equals("--route", StringComparison.OrdinalIgnoreCase));

        if (index < 0)
            return false;

        if (index + 1 >= args.Length)
        {
            output.WriteLine("Использование: Fenrir.exe --route \"текст команды\"");
            return true;
        }

        string command = string.Join(" ", args.Skip(index + 1));

        string? serviceCommand = DescribeServiceCommand(command);
        if (serviceCommand is not null)
        {
            output.WriteLine($"🔎 Команда: {command}");
            output.WriteLine($"   Служебная команда: {serviceCommand}");
            return true;
        }

        RoutingResult result = new IntentRouter(skills).Route(command);

        Print(command, result, output);
        return true;
    }

    public static string? DescribeServiceCommand(string input)
    {
        if (CommandText.IsExit(input))
            return "выход";

        if (CommandText.IsHelpRequest(input))
            return "справка";

        if (CommandText.IsVoiceListRequest(input))
            return "список голосов";

        return null;
    }

    public static void Print(string command, RoutingResult result, TextWriter output)
    {
        output.WriteLine($"🔎 Команда: {command}");
        output.WriteLine($"   Нормализовано: {TextNormalizer.Normalize(command)}");

        if (result.Best is null)
        {
            output.WriteLine("   Совпадений нет.");
            return;
        }

        output.WriteLine(
            $"   Лучший навык: {result.Best.Skill.Name} " +
            $"({result.Best.Skill.Description})");
        output.WriteLine(
            $"   Триггер: «{result.Best.Trigger.DisplayPhrase}», " +
            $"score {result.Best.Score}");

        if (result.IsAmbiguous)
            output.WriteLine("   ⚠️ Неоднозначно: несколько навыков подходят одинаково.");

        output.WriteLine("   Кандидаты:");

        foreach (SkillMatch candidate in result.Candidates)
        {
            output.WriteLine(
                $"     - {candidate.Skill.Name}: " +
                $"«{candidate.Trigger.DisplayPhrase}», score {candidate.Score}");
        }
    }
}
