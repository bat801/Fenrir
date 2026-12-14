using Fenrir.Core.Models;
using Fenrir.Core.Routing;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;

namespace Fenrir.Core.App;

public enum CommandLoopState
{
    Continue,
    Exit
}

/// <summary>
/// Обрабатывает команды одну за другой: служебные фразы, маршрутизация,
/// уточнение неоднозначности, подтверждение и выполнение навыка.
/// Не зависит от консоли, поэтому покрывается тестами.
/// </summary>
public sealed class CommandLoop
{
    private readonly IReadOnlyList<ISkill> _skills;
    private readonly IntentRouter _router;
    private readonly IInputSource _input;
    private readonly ISpeechService _speech;
    private readonly TextWriter _output;

    public CommandLoop(
        IReadOnlyList<ISkill> skills,
        IInputSource input,
        ISpeechService speech,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(output);

        _skills = skills;
        _router = new IntentRouter(skills);
        _input = input;
        _speech = speech;
        _output = output;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                string input = await _input.ReadAsync(cancellationToken);

                if (string.IsNullOrWhiteSpace(input))
                    continue;

                CommandLoopState state = await ProcessAsync(input, cancellationToken);

                if (state == CommandLoopState.Exit)
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task<CommandLoopState> ProcessAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        if (CommandText.IsExit(input))
        {
            _output.WriteLine("До свидания, сэр.");
            _speech.Speak("До свидания, сэр.");
            return CommandLoopState.Exit;
        }

        if (CommandText.IsVoiceListRequest(input))
        {
            _speech.ListVoices();
            return CommandLoopState.Continue;
        }

        if (CommandText.IsHelpRequest(input))
        {
            PrintHelp();
            _speech.Speak("Вот что я умею.");
            return CommandLoopState.Continue;
        }

        RoutingResult routing = _router.Route(input);

        if (routing.Best is null)
        {
            _output.WriteLine("🤔 Не понял команду. Скажите «что ты умеешь».");
            _speech.Speak("Не понял команду.");
            return CommandLoopState.Continue;
        }

        ISkill? matchedSkill = routing.IsAmbiguous
            ? await ResolveAmbiguityAsync(routing, cancellationToken)
            : routing.Best.Skill;

        if (matchedSkill is null)
        {
            _output.WriteLine("❌ Уточнение отменено.");
            _speech.Speak("Отменено.");
            return CommandLoopState.Continue;
        }

        if (matchedSkill.RequiresConfirmation &&
            !await ConfirmAsync(matchedSkill, cancellationToken))
        {
            _output.WriteLine("❌ Действие отменено.");
            _speech.Speak("Действие отменено.");
            return CommandLoopState.Continue;
        }

        CommandResult result = await matchedSkill.ExecuteAsync(input);

        _output.WriteLine(result.Success ? $"✅ {result.Message}" : $"❌ {result.Message}");
        _speech.Speak(result.SpeechMessage ?? result.Message);

        return CommandLoopState.Continue;
    }

    private async Task<bool> ConfirmAsync(ISkill skill, CancellationToken cancellationToken)
    {
        _output.WriteLine($"⚠️ {skill.ConfirmationPrompt}");
        _speech.SpeakSync(skill.ConfirmationPrompt);

        string answer = await _input.ReadAsync(cancellationToken);
        return CommandText.IsConfirmationYes(answer);
    }

    private async Task<ISkill?> ResolveAmbiguityAsync(
        RoutingResult routing,
        CancellationToken cancellationToken)
    {
        RoutingResult current = routing;

        while (true)
        {
            SkillMatch[] candidates = current.Candidates.Take(5).ToArray();

            _output.WriteLine("🤔 Уточните, что вы имели в виду:");

            for (int i = 0; i < candidates.Length; i++)
            {
                _output.WriteLine(
                    $"   {i + 1}. {candidates[i].Skill.Description} — " +
                    $"«{candidates[i].Trigger.DisplayPhrase}»");
            }

            _output.WriteLine("   Введите номер, другую команду или «отмена».");
            _speech.SpeakSync("Уточните, пожалуйста, команду.");

            string answer = await _input.ReadAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(answer) || CommandText.IsCancel(answer))
                return null;

            string trimmed = answer.Trim().TrimEnd('.');

            if (int.TryParse(trimmed, out int index) &&
                index >= 1 &&
                index <= candidates.Length)
            {
                return candidates[index - 1].Skill;
            }

            RoutingResult next = _router.Route(answer);

            if (next.Best is null)
            {
                _output.WriteLine("🤔 Не понял. Введите номер из списка или «отмена».");
                _speech.Speak("Не понял. Введите номер из списка.");
                continue;
            }

            if (!next.IsAmbiguous)
                return next.Best.Skill;

            current = next;
        }
    }

    private void PrintHelp()
    {
        _output.WriteLine("\n🤖 Что я умею:");

        foreach (ISkill skill in _skills)
        {
            string example = skill.Triggers.Count > 0
                ? skill.Triggers[0].DisplayPhrase
                : "—";

            _output.WriteLine($"   • {skill.Description} — «{example}»");
        }

        _output.WriteLine("   • Список голосов — «список голосов»");
        _output.WriteLine("   • Выход — «выход»\n");
    }
}
