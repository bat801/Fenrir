using Fenrir.Core.App;
using Fenrir.Core.Models;
using Fenrir.Core.Routing;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class CommandLoopTests
{
    [Theory]
    [InlineData("выход")]
    [InlineData("exit")]
    [InlineData("выйти")]
    [InlineData("заверши")]
    [InlineData("пока")]
    public async Task ProcessAsync_ExitSynonyms_ReturnExit(string input)
    {
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(Array.Empty<ISkill>(), new QueueInput(), speech, out _);

        CommandLoopState state = await loop.ProcessAsync(input);

        Assert.Equal(CommandLoopState.Exit, state);
        Assert.Contains(
            speech.Spoken,
            text => text.Contains("До свидания", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProcessAsync_HelpRequest_PrintsSkills()
    {
        var skill = new FakeSkill("time", "который час", description: "Время и дата");
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput(),
            speech,
            out StringWriter output);

        CommandLoopState state = await loop.ProcessAsync("что ты умеешь");

        Assert.Equal(CommandLoopState.Continue, state);
        Assert.Contains("Время и дата", output.ToString());
        Assert.Contains(
            speech.Spoken,
            text => text.Contains("Вот что я умею", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProcessAsync_UnknownCommand_ReportsNoMatch()
    {
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            Array.Empty<ISkill>(),
            new QueueInput(),
            speech,
            out StringWriter output);

        CommandLoopState state = await loop.ProcessAsync("включи персонажа");

        Assert.Equal(CommandLoopState.Continue, state);
        Assert.Contains("Не понял", output.ToString());
        Assert.Contains(speech.Spoken, text => text.Contains("Не понял", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProcessAsync_ConfirmationAccepted_ExecutesSkill()
    {
        var skill = new FakeSkill("cleanup", "очисти мусор", requiresConfirmation: true);
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput("да"),
            new FakeSpeech(),
            out _);

        await loop.ProcessAsync("очисти мусор");

        Assert.Equal(1, skill.Executions);
        Assert.Equal("очисти мусор", skill.LastCommand);
    }

    [Fact]
    public async Task ProcessAsync_ConfirmationDeclined_DoesNotExecute()
    {
        var skill = new FakeSkill("cleanup", "очисти мусор", requiresConfirmation: true);
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput("нет"),
            new FakeSpeech(),
            out _);

        await loop.ProcessAsync("очисти мусор");

        Assert.Equal(0, skill.Executions);
    }

    [Theory]
    [InlineData("да")]
    [InlineData("да, давай")]
    [InlineData("конечно")]
    public async Task ProcessAsync_ConfirmationVariants_ExecuteSkill(string answer)
    {
        var skill = new FakeSkill("cleanup", "очисти мусор", requiresConfirmation: true);
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput(answer),
            new FakeSpeech(),
            out _);

        await loop.ProcessAsync("очисти мусор");

        Assert.Equal(1, skill.Executions);
    }

    [Fact]
    public async Task ProcessAsync_AmbiguousCommand_SelectsCandidateByNumber()
    {
        var first = new FakeSkill("first", "сделай уборку");
        var second = new FakeSkill("second", "сделай уборку");
        CommandLoop loop = CreateLoop(
            new ISkill[] { first, second },
            new QueueInput("1"),
            new FakeSpeech(),
            out StringWriter output);

        await loop.ProcessAsync("сделай уборку");

        Assert.Equal(1, first.Executions);
        Assert.Equal(0, second.Executions);
        Assert.Contains("Уточните", output.ToString());
    }

    [Fact]
    public async Task ProcessAsync_AmbiguousCommand_CancelDoesNotExecute()
    {
        var first = new FakeSkill("first", "сделай уборку");
        var second = new FakeSkill("second", "сделай уборку");
        CommandLoop loop = CreateLoop(
            new ISkill[] { first, second },
            new QueueInput("отмена"),
            new FakeSpeech(),
            out _);

        await loop.ProcessAsync("сделай уборку");

        Assert.Equal(0, first.Executions);
        Assert.Equal(0, second.Executions);
    }

    [Fact]
    public async Task ProcessAsync_VoiceListRequest_ListsVoices()
    {
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            Array.Empty<ISkill>(),
            new QueueInput(),
            speech,
            out _);

        await loop.ProcessAsync("список голосов");

        Assert.Equal(1, speech.VoiceListCalls);
    }

    [Fact]
    public async Task RunAsync_ProcessesCommandsUntilExit()
    {
        var skill = new FakeSkill("time", "который час", description: "Время");
        var speech = new FakeSpeech();
        var input = new QueueInput("который час", "выход");
        CommandLoop loop = CreateLoop(new ISkill[] { skill }, input, speech, out StringWriter output);

        await loop.RunAsync();

        Assert.Equal(1, skill.Executions);
        Assert.Equal(2, input.ReadCount);
        Assert.Contains("✅ готово", output.ToString());
        Assert.Contains(speech.Spoken, text => text.Contains("До свидания"));
    }

    [Fact]
    public async Task RunAsync_SkipsBlankInput()
    {
        var input = new QueueInput(string.Empty, "   ", "выход");
        CommandLoop loop = CreateLoop(Array.Empty<ISkill>(), input, new FakeSpeech(), out _);

        await loop.RunAsync();

        Assert.Equal(3, input.ReadCount);
    }

    [Fact]
    public async Task RunAsync_CancelledBeforeStart_DoesNotReadInput()
    {
        var input = new QueueInput("выход");
        CommandLoop loop = CreateLoop(Array.Empty<ISkill>(), input, new FakeSpeech(), out _);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await loop.RunAsync(cancellation.Token);

        Assert.Equal(0, input.ReadCount);
    }

    [Fact]
    public async Task RunAsync_CancelledInput_StopsWithoutException()
    {
        var input = new CanceledInput();
        CommandLoop loop = CreateLoop(Array.Empty<ISkill>(), input, new FakeSpeech(), out _);

        await loop.RunAsync();

        Assert.Equal(1, input.ReadCount);
    }

    [Fact]
    public async Task RunAsync_StopsAfterExit()
    {
        var skill = new FakeSkill("time", "который час", description: "Время");
        var input = new QueueInput("выход", "который час");
        CommandLoop loop = CreateLoop(new ISkill[] { skill }, input, new FakeSpeech(), out _);

        await loop.RunAsync();

        Assert.Equal(1, input.ReadCount);
        Assert.Equal(0, skill.Executions);
    }

    [Fact]
    public async Task RunAsync_HandlesConfirmationBetweenCommands()
    {
        var skill = new FakeSkill(
            "cleanup",
            "очисти мусор",
            requiresConfirmation: true);
        var input = new QueueInput("очисти мусор", "да", "выход");
        CommandLoop loop = CreateLoop(new ISkill[] { skill }, input, new FakeSpeech(), out _);

        await loop.RunAsync();

        Assert.Equal(1, skill.Executions);
        Assert.Equal(3, input.ReadCount);
    }

    [Fact]
    public async Task RunAsync_CancellationDuringConfirmation_StopsGracefully()
    {
        var skill = new FakeSkill(
            "cleanup",
            "очисти мусор",
            requiresConfirmation: true);
        var input = new CancelOnSecondReadInput("очисти мусор");
        CommandLoop loop = CreateLoop(new ISkill[] { skill }, input, new FakeSpeech(), out _);

        await loop.RunAsync();

        Assert.Equal(2, input.ReadCount);
        Assert.Equal(0, skill.Executions);
    }

    [Fact]
    public async Task ProcessAsync_ConfirmationPrompt_IsPrintedAndSpoken()
    {
        var skill = new FakeSkill(
            "cleanup",
            "очисти мусор",
            requiresConfirmation: true);
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput("да"),
            speech,
            out StringWriter output);

        await loop.ProcessAsync("очисти мусор");

        Assert.Contains("⚠️ Подтвердить?", output.ToString());
        Assert.Contains("Подтвердить?", speech.Synchronous);
        Assert.Equal(1, skill.Executions);
    }

    [Fact]
    public async Task ProcessAsync_DeclinedConfirmation_ReportsCancellation()
    {
        var skill = new FakeSkill(
            "cleanup",
            "очисти мусор",
            requiresConfirmation: true);
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput("нет"),
            speech,
            out StringWriter output);

        await loop.ProcessAsync("очисти мусор");

        Assert.Equal(0, skill.Executions);
        Assert.Contains("Действие отменено.", output.ToString());
        Assert.Contains(speech.Spoken, text => text.Contains("Действие отменено."));
    }

    [Fact]
    public async Task ProcessAsync_SkillFailure_UsesSpeechMessage()
    {
        var skill = new FakeSkill(
            "bad",
            "сломайся",
            result: CommandResult.Fail("не вышло", "голосом"));
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput(),
            speech,
            out StringWriter output);

        await loop.ProcessAsync("сломайся");

        Assert.Contains("❌ не вышло", output.ToString());
        Assert.Contains("голосом", speech.Spoken);
    }

    [Fact]
    public async Task ProcessAsync_SuccessWithoutSpeech_RepeatsMessage()
    {
        var skill = new FakeSkill("time", "который час");
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            new ISkill[] { skill },
            new QueueInput(),
            speech,
            out StringWriter output);

        await loop.ProcessAsync("который час");

        Assert.Contains("✅ готово", output.ToString());
        Assert.Contains("готово", speech.Spoken);
    }

    [Fact]
    public async Task ProcessAsync_Ambiguous_RepeatedCommandResolves()
    {
        var first = new FakeSkill("first", "сделай уборку");
        var second = new FakeSkill("second", "сделай уборку");
        var browser = new FakeSkill("browser", "открой браузер");
        var input = new QueueInput("открой браузер");
        CommandLoop loop = CreateLoop(
            new ISkill[] { first, second, browser },
            input,
            new FakeSpeech(),
            out _);

        await loop.ProcessAsync("сделай уборку");

        Assert.Equal(0, first.Executions);
        Assert.Equal(0, second.Executions);
        Assert.Equal(1, browser.Executions);
    }

    [Fact]
    public async Task ProcessAsync_Ambiguous_InvalidAnswerLoopsThenCancels()
    {
        var first = new FakeSkill("first", "сделай уборку");
        var second = new FakeSkill("second", "сделай уборку");
        var input = new QueueInput("абракадабра", "отмена");
        CommandLoop loop = CreateLoop(
            new ISkill[] { first, second },
            input,
            new FakeSpeech(),
            out StringWriter output);

        await loop.ProcessAsync("сделай уборку");

        Assert.Equal(0, first.Executions);
        Assert.Equal(0, second.Executions);
        Assert.Contains("Не понял. Введите номер", output.ToString());
        Assert.Contains("Уточнение отменено.", output.ToString());
    }

    [Fact]
    public async Task ProcessAsync_Ambiguous_OutOfRangeNumberLoopsThenCancels()
    {
        var first = new FakeSkill("first", "сделай уборку");
        var second = new FakeSkill("second", "сделай уборку");
        var input = new QueueInput("9", "отмена");
        CommandLoop loop = CreateLoop(
            new ISkill[] { first, second },
            input,
            new FakeSpeech(),
            out StringWriter output);

        await loop.ProcessAsync("сделай уборку");

        string text = output.ToString();
        int prompts = text.Split("Уточните, что вы имели в виду").Length - 1;

        Assert.Equal(2, prompts);
        Assert.Equal(0, first.Executions);
        Assert.Equal(0, second.Executions);
    }

    [Fact]
    public async Task ProcessAsync_Ambiguous_BlankAnswerCancels()
    {
        var first = new FakeSkill("first", "сделай уборку");
        var second = new FakeSkill("second", "сделай уборку");
        var speech = new FakeSpeech();
        CommandLoop loop = CreateLoop(
            new ISkill[] { first, second },
            new QueueInput(string.Empty),
            speech,
            out StringWriter output);

        await loop.ProcessAsync("сделай уборку");

        Assert.Equal(0, first.Executions);
        Assert.Equal(0, second.Executions);
        Assert.Contains("Уточнение отменено.", output.ToString());
        Assert.Contains(speech.Spoken, text => text.Contains("Отменено."));
    }

    private static CommandLoop CreateLoop(
        IReadOnlyList<ISkill> skills,
        IInputSource input,
        FakeSpeech speech,
        out StringWriter output)
    {
        output = new StringWriter();
        return new CommandLoop(skills, input, speech, output);
    }

    private sealed class QueueInput : IInputSource
    {
        private readonly Queue<string> _answers;

        public QueueInput(params string[] answers)
        {
            _answers = new Queue<string>(answers);
        }

        public int ReadCount { get; private set; }

        public Task<string> ReadAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult(_answers.Count > 0 ? _answers.Dequeue() : string.Empty);
        }
    }

    private sealed class CanceledInput : IInputSource
    {
        public int ReadCount { get; private set; }

        public Task<string> ReadAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromException<string>(new OperationCanceledException(cancellationToken));
        }
    }

    private sealed class CancelOnSecondReadInput : IInputSource
    {
        private readonly string _firstAnswer;

        public CancelOnSecondReadInput(string firstAnswer)
        {
            _firstAnswer = firstAnswer;
        }

        public int ReadCount { get; private set; }

        public Task<string> ReadAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;

            return ReadCount == 1
                ? Task.FromResult(_firstAnswer)
                : Task.FromException<string>(new OperationCanceledException(cancellationToken));
        }
    }

    private sealed class FakeSpeech : ISpeechService
    {
        public List<string> Spoken { get; } = new();

        public List<string> Synchronous { get; } = new();

        public int VoiceListCalls { get; private set; }

        public void Speak(string text) => Spoken.Add(text);

        public void SpeakSync(string text) => Synchronous.Add(text);

        public void ListVoices() => VoiceListCalls++;
    }

    private sealed class FakeSkill : ISkill
    {
        private readonly CommandResult? _result;

        public FakeSkill(
            string name,
            string trigger,
            string? description = null,
            bool requiresConfirmation = false,
            CommandResult? result = null)
        {
            Name = name;
            Description = description ?? name;
            Triggers = new[] { new SkillTrigger(trigger) };
            RequiresConfirmation = requiresConfirmation;
            _result = result;
        }

        public string Name { get; }

        public string Description { get; }

        public IReadOnlyList<SkillTrigger> Triggers { get; }

        public bool RequiresConfirmation { get; }

        public string ConfirmationPrompt => "Подтвердить?";

        public int Executions { get; private set; }

        public string? LastCommand { get; private set; }

        public Task<CommandResult> ExecuteAsync(string command)
        {
            Executions++;
            LastCommand = command;
            return Task.FromResult(_result ?? CommandResult.Ok("готово"));
        }
    }
}
