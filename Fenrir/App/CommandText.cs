using Fenrir.Core.Routing;

namespace Fenrir.Core.App;

/// <summary>
/// Распознаёт служебные команды (выход, справка, отмена, подтверждение)
/// по нормализованному тексту, а не по подстрокам.
/// </summary>
public static class CommandText
{
    public static bool IsExit(string input)
    {
        string normalized = TextNormalizer.Normalize(input);

        return normalized is
            "выход" or
            "выйти" or
            "exit" or
            "quit" or
            "заверши" or
            "завершись" or
            "закрыть" or
            "пока";
    }

    public static bool IsVoiceListRequest(string input)
    {
        string normalized = TextNormalizer.Normalize(input);

        return normalized is
            "список голосов" or
            "голоса" or
            "доступные голоса";
    }

    public static bool IsHelpRequest(string input)
    {
        string normalized = TextNormalizer.Normalize(input);

        return normalized is
            "помощь" or
            "помоги" or
            "help" or
            "команды" or
            "список команд" or
            "что ты умеешь" or
            "что ты умеешь делать" or
            "что умеешь";
    }

    public static bool IsCancel(string input)
    {
        string normalized = TextNormalizer.Normalize(input);

        return normalized is
            "отмена" or
            "отменить" or
            "отбой" or
            "нет" or
            "cancel";
    }

    public static bool IsConfirmationYes(string input)
    {
        string normalized = TextNormalizer.Normalize(input);

        if (normalized is
            "да" or
            "yes" or
            "y" or
            "ага" or
            "угу" or
            "ок" or
            "окей" or
            "давай" or
            "конечно" or
            "подтверждаю" or
            "подтвердить")
        {
            return true;
        }

        return normalized.StartsWith("да ", StringComparison.Ordinal) ||
               normalized.StartsWith("конечно ", StringComparison.Ordinal);
    }
}
