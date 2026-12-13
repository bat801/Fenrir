using Fenrir.Core.App;

namespace Fenrir.Tests;

public sealed class CommandTextTests
{
    [Theory]
    [InlineData("да", true)]
    [InlineData("Да!", true)]
    [InlineData("да, давай", true)]
    [InlineData("конечно да", true)]
    [InlineData("нет", false)]
    [InlineData("отмена", false)]
    public void IsConfirmationYes_RecognizesVariants(string input, bool expected)
    {
        Assert.Equal(expected, CommandText.IsConfirmationYes(input));
    }

    [Theory]
    [InlineData("выход", true)]
    [InlineData("Выйти.", true)]
    [InlineData("заверши", true)]
    [InlineData("покажи время", false)]
    public void IsExit_RecognizesVariants(string input, bool expected)
    {
        Assert.Equal(expected, CommandText.IsExit(input));
    }

    [Theory]
    [InlineData("что ты умеешь", true)]
    [InlineData("помощь", true)]
    [InlineData("сколько времени", false)]
    public void IsHelpRequest_RecognizesVariants(string input, bool expected)
    {
        Assert.Equal(expected, CommandText.IsHelpRequest(input));
    }
}
