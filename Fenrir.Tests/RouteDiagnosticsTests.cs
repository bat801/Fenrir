using Fenrir.Core.App;
using Fenrir.Core.Skills;

namespace Fenrir.Tests;

public sealed class RouteDiagnosticsTests
{
    [Fact]
    public void TryHandle_RouteCommand_PrintsBestSkill()
    {
        var output = new StringWriter();

        bool handled = RouteDiagnostics.TryHandle(
            new[] { "--route", "сколько", "времени" },
            SkillCatalog.CreateDefault(),
            output);

        Assert.True(handled);
        Assert.Contains("time", output.ToString());
    }

    [Fact]
    public void TryHandle_HelpCommand_PrintsServiceCommand()
    {
        var output = new StringWriter();

        bool handled = RouteDiagnostics.TryHandle(
            new[] { "--route", "что", "ты", "умеешь" },
            SkillCatalog.CreateDefault(),
            output);

        Assert.True(handled);
        Assert.Contains("справка", output.ToString());
    }

    [Fact]
    public void TryHandle_NoRouteFlag_ReturnsFalse()
    {
        var output = new StringWriter();

        Assert.False(RouteDiagnostics.TryHandle(
            Array.Empty<string>(),
            SkillCatalog.CreateDefault(),
            output));
    }
}
