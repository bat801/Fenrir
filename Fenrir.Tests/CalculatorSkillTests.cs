using Fenrir.Core.Models;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class CalculatorSkillTests
{
    private readonly CalculatorSkill _skill = new();

    [Theory]
    [InlineData("сколько будет 2 плюс 2", "2 + 2 = 4")]
    [InlineData("посчитай два плюс сто", "2 + 100 = 102")]
    [InlineData("три умножить на семь", "3 * 7 = 21")]
    [InlineData("2 + 2 * 2", "2 + 2 * 2 = 6")]
    [InlineData("(2 + 3) * 4", "(2 + 3) * 4 = 20")]
    [InlineData("2 минус 5", "2 - 5 = -3")]
    [InlineData("сколько будет 2 плюс 2 пожалуйста", "2 + 2 = 4")]
    public async Task ExecuteAsync_Expressions_ReturnResult(
        string command,
        string expected)
    {
        CommandResult result = await _skill.ExecuteAsync(command);

        Assert.True(result.Success);
        Assert.Equal(expected, result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_FractionalResult_ReportsExpression()
    {
        CommandResult result = await _skill.ExecuteAsync("сколько будет 2.5 плюс 1");

        Assert.True(result.Success);
        Assert.StartsWith("2.5 + 1 = ", result.Message);
    }

    [Theory]
    [InlineData("десять разделить на ноль")]
    [InlineData("ноль разделить на ноль")]
    public async Task ExecuteAsync_DivisionByZero_ReturnsFailure(string command)
    {
        CommandResult result = await _skill.ExecuteAsync(command);

        Assert.False(result.Success);
        Assert.Equal("На ноль делить нельзя.", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_IncompleteExpression_ReturnsFailure()
    {
        CommandResult result = await _skill.ExecuteAsync("посчитай 2 плюс");

        Assert.False(result.Success);
        Assert.Contains("Ошибка при вычислении", result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_NoExpression_ReturnsFailure()
    {
        CommandResult result = await _skill.ExecuteAsync("посчитай");

        Assert.False(result.Success);
        Assert.Equal(
            "Не нашёл математическое выражение в команде.",
            result.Message);
    }
}
