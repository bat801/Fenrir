using System.ComponentModel;
using Fenrir.Core.Configuration;
using Fenrir.Core.Models;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class SystemSkillTests
{
    [Fact]
    public async Task ExecuteAsync_Shutdown_UsesConfiguredDelay()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(
            new SystemControlConfig { ShutdownDelaySeconds = 30 },
            actions);

        CommandResult result = await skill.ExecuteAsync("выключи компьютер");

        Assert.True(result.Success);
        Assert.Equal(new[] { "shutdown:30" }, actions.Calls);
        Assert.Contains("через 30 с", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_RestartWithoutDelay_ReportsImmediately()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(
            new SystemControlConfig { ShutdownDelaySeconds = 0 },
            actions);

        CommandResult result = await skill.ExecuteAsync("перезагрузи компьютер");

        Assert.True(result.Success);
        Assert.Equal(new[] { "restart:0" }, actions.Calls);
        Assert.Contains("(сразу)", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_CancelShutdown_CancelsScheduledAction()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("отмени выключение");

        Assert.True(result.Success);
        Assert.Equal(new[] { "cancel" }, actions.Calls);
        Assert.Contains("Отменил", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_SleepRequestsHibernate()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("усыпи компьютер");

        Assert.True(result.Success);
        Assert.Equal(new[] { "hibernate" }, actions.Calls);
    }

    [Fact]
    public async Task ExecuteAsync_LockWorkstation_ReportsSuccess()
    {
        var actions = new FakeSystemActions { LockResult = true };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("заблокируй экран");

        Assert.True(result.Success);
        Assert.Equal("Экран заблокирован.", result.Message);
        Assert.Equal(new[] { "lock" }, actions.Calls);
    }

    [Fact]
    public async Task ExecuteAsync_LockWorkstationRefused_ReturnsFailure()
    {
        var actions = new FakeSystemActions { LockResult = false };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("заблокируй экран");

        Assert.False(result.Success);
        Assert.Equal("Не удалось заблокировать экран.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_LockWorkstationThrows_ReturnsFailure()
    {
        var actions = new FakeSystemActions { Error = new InvalidOperationException("boom") };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("заблокируй экран");

        Assert.False(result.Success);
        Assert.Equal("Ошибка: boom", result.Message);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(10, 5)]
    [InlineData(15, 8)]
    public async Task ExecuteAsync_VolumeUp_ConvertsPercentToKeyPresses(
        int stepPercent,
        int expectedPresses)
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(
            new SystemControlConfig { VolumeStepPercent = stepPercent },
            actions);

        CommandResult result = await skill.ExecuteAsync("сделай громче");

        Assert.True(result.Success);
        Assert.Equal(
            new[] { $"volume:Up:{expectedPresses}" },
            actions.Calls);
        Assert.Equal("Сделал громче.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_VolumeDown_PressesVolumeDown()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(
            new SystemControlConfig { VolumeStepPercent = 10 },
            actions);

        CommandResult result = await skill.ExecuteAsync("сделай тише");

        Assert.True(result.Success);
        Assert.Equal(new[] { "volume:Down:5" }, actions.Calls);
        Assert.Equal("Сделал тише.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Mute_TogglesMuteAndReportsState()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("выключи звук");

        Assert.True(result.Success);
        Assert.Equal(new[] { "volume:Mute:1" }, actions.Calls);
        Assert.Equal("Звук выключен.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Unmute_TogglesMuteAndReportsState()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("включи звук");

        Assert.True(result.Success);
        Assert.Equal(new[] { "volume:Mute:1" }, actions.Calls);
        Assert.Equal("Звук включен.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_TaskManager_OpensIt()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("открой диспетчер задач");

        Assert.True(result.Success);
        Assert.Equal(new[] { "taskmgr" }, actions.Calls);
        Assert.Equal("Открываю диспетчер задач.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_TaskManagerWithoutRights_ExplainsAdminRequirement()
    {
        var actions = new FakeSystemActions { Error = new Win32Exception() };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("открой диспетчер задач");

        Assert.False(result.Success);
        Assert.Contains("Недостаточно прав", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_TaskManagerFails_ReturnsReason()
    {
        var actions = new FakeSystemActions { Error = new InvalidOperationException("boom") };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("открой диспетчер задач");

        Assert.False(result.Success);
        Assert.Equal("Не удалось открыть: boom", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_ShutdownFails_ReturnsFailure()
    {
        var actions = new FakeSystemActions { Error = new InvalidOperationException("boom") };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("выключи компьютер");

        Assert.False(result.Success);
        Assert.Equal("Ошибка: boom", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_VolumeChangeFails_ReturnsFailure()
    {
        var actions = new FakeSystemActions { Error = new InvalidOperationException("boom") };
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("сделай громче");

        Assert.False(result.Success);
        Assert.Equal("Не удалось изменить громкость: boom", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCommand_ReturnsFailure()
    {
        var skill = new SystemSkill(system: new FakeSystemActions());

        CommandResult result = await skill.ExecuteAsync("сделай кофе");

        Assert.False(result.Success);
        Assert.Equal("Неизвестная системная команда.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_NegatedCommand_IsRejected()
    {
        var actions = new FakeSystemActions();
        var skill = new SystemSkill(system: actions);

        CommandResult result = await skill.ExecuteAsync("не выключай компьютер");

        Assert.False(result.Success);
        Assert.Empty(actions.Calls);
    }

    private sealed class FakeSystemActions : ISystemActions
    {
        public List<string> Calls { get; } = new();

        public bool LockResult { get; set; } = true;

        public Exception? Error { get; set; }

        public void Shutdown(int delaySeconds) => Record($"shutdown:{delaySeconds}");

        public void Restart(int delaySeconds) => Record($"restart:{delaySeconds}");

        public void CancelShutdown() => Record("cancel");

        public void Hibernate() => Record("hibernate");

        public void OpenTaskManager() => Record("taskmgr");

        public bool LockWorkstation()
        {
            if (Error is not null)
                throw Error;

            Calls.Add("lock");
            return LockResult;
        }

        public void PressVolumeKey(VolumeKey key, int presses)
            => Record($"volume:{key}:{presses}");

        private void Record(string call)
        {
            if (Error is not null)
                throw Error;

            Calls.Add(call);
        }
    }
}
