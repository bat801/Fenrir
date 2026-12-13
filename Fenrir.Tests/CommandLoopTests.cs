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

        public Task<string> ReadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_answers.Count > 0 ? _answers.Dequeue() : string.Empty);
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
        public FakeSkill(
            string name,
            string trigger,
            string? description = null,
            bool requiresConfirmation = false)
        {
            Name = name;
            Description = description ?? name;
            Triggers = new[] { new SkillTrigger(trigger) };
            RequiresConfirmation = requiresConfirmation;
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
            return Task.FromResult(CommandResult.Ok("готово"));
        }
    }
}
